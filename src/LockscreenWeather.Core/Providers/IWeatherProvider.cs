using System.Globalization;
using System.Text.Json;

namespace LockscreenWeather.Core;

public enum FetchKind
{
    /// <summary>Widget card: current + daily.</summary>
    Card,
    /// <summary>Weather screen: current + hourly + daily.</summary>
    Detail,
    /// <summary>"Test key" button: 1 smallest possible request.</summary>
    KeyTest,
}

/// <summary>Metrics is used by Open-Meteo only (to choose variables); other providers always return all fields.</summary>
public sealed record WeatherRequest(FetchKind Kind, IReadOnlyCollection<Metric> Metrics)
{
    public static WeatherRequest Detail { get; } = new(FetchKind.Detail, []);
    public static WeatherRequest KeyTest { get; } = new(FetchKind.KeyTest, []);
}

/// <summary>FetchedAt != null when the data comes from the provider's own stored copy (MET: not asked again within 3 hours).</summary>
public sealed record ProviderData(WeatherSnapshot Weather, DateTimeOffset? FetchedAt = null);

/// <summary>
/// 1 weather provider. Returns data converted to °C, km/h, hPa, meters, %, internal WMO codes.
/// Fields the provider does not have -> null, never inferred. Errors -> ProviderApiException / HttpRequestException / JsonException.
/// </summary>
public interface IWeatherProvider
{
    ProviderInfo Info { get; }

    /// <summary>Maximum number of places in 1 call of FetchAsync (Open-Meteo can combine them, others 1).</summary>
    int MaxPlacesPerFetch { get; }

    /// <summary>Returns exactly 1 element per place, in the same order.</summary>
    Task<IReadOnlyList<ProviderData>> FetchAsync(IReadOnlyList<Place> places, WeatherRequest request, CancellationToken cancellationToken);
}

public enum RejectReason { Other, BadKey, MissingKey, QuotaExceeded, AppCapReached }

/// <summary>The provider rejected the request (HTTP 4xx), or the app did not send it (missing key, own limit reached).</summary>
public class ProviderApiException(int statusCode, RejectReason kind, string message) : Exception(message)
{
    public ProviderApiException(int statusCode, RejectReason kind, LocalText text) : this(statusCode, kind, text.ToString()) => Text = text;

    /// <summary>null = Message is verbatim from the server, not translated.</summary>
    public LocalText? Text { get; }

    public int StatusCode { get; } = statusCode;
    public RejectReason Kind { get; } = kind;

    /// <summary>The error would repeat for every place -> the remaining places are not asked.</summary>
    public bool AffectsEveryPlace => Kind != RejectReason.Other;
}

internal static class ProviderHttp
{
    public static bool IsTransient(Exception ex, CancellationToken ct) =>
        ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested);

    /// <summary>
    /// GET + at most 1 retry for temporary errors (network, timeout, 5xx). 4xx is a wrong request -> no retry.
    /// newRequest runs again for every send (this is where calls are counted / the limit is checked).
    /// </summary>
    public static async Task<string> GetAsync(
        HttpClient http, Func<HttpRequestMessage> newRequest, Func<int, string, ProviderApiException> reject, CancellationToken ct)
    {
        try
        {
            return await GetOnceAsync(http, newRequest, reject, ct);
        }
        catch (Exception ex) when (IsTransient(ex, ct))
        {
            return await GetOnceAsync(http, newRequest, reject, ct);
        }
    }

    private static async Task<string> GetOnceAsync(
        HttpClient http, Func<HttpRequestMessage> newRequest, Func<int, string, ProviderApiException> reject, CancellationToken ct)
    {
        using var request = newRequest();
        using var response = await http.SendAsync(request, ct);
        string body = await response.Content.ReadAsStringAsync(ct);
        if ((int)response.StatusCode is >= 400 and < 500) throw reject((int)response.StatusCode, body);
        response.EnsureSuccessStatusCode();
        return body;
    }

    public static string Coord(double value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>Reads JSON and tolerates errors field by field: missing / null / wrong type -> null.</summary>
internal static class JsonRead
{
    public static JsonElement? Obj(this JsonElement? e, string name) =>
        e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Object ? v : null;

    public static IEnumerable<JsonElement?> Items(this JsonElement? e, string name) =>
        e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array
            ? v.EnumerateArray().Select(x => (JsonElement?)x).ToList()
            : [];

    public static double? Num(this JsonElement? e, string name) =>
        e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number
        && v.TryGetDouble(out double d) && double.IsFinite(d) ? d : null;

    public static int? Int(this JsonElement? e, string name) => Round(e.Num(name));

    public static string? Str(this JsonElement? e, string name) =>
        e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    public static int? Round(double? d) => d is { } x ? (int)Math.Round(x, MidpointRounding.AwayFromZero) : null;

    /// <summary>0..1 -> percent.</summary>
    public static int? Percent(double? fraction) => Round(fraction * 100);

    public static double Must(double? value, string name) => value ?? throw new JsonException($"Missing required field '{name}'.");

    public static JsonElement Must(JsonElement? value, string name) => value ?? throw new JsonException($"Missing required block '{name}'.");

    public static DateTimeOffset? Time(this JsonElement? e, string name) =>
        DateTimeOffset.TryParse(e.Str(name), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) ? t : null;

    /// <summary>The time zone must be found: a wrong time zone means wrong days in the whole forecast.</summary>
    public static PlaceZone Zone(string? id, DateTimeOffset at, double? offsetSeconds = null)
    {
        if (id is { Length: > 0 } && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var tz))
            return new PlaceZone(id, (int)tz.GetUtcOffset(at).TotalSeconds);
        if (id is { Length: > 0 } && offsetSeconds is { } s) return new PlaceZone(id, (int)s);
        throw new JsonException("The time zone of the place is unknown.");
    }
}
