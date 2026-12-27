using System.Globalization;
using System.Text.Json;

namespace LockscreenWeather.Core;

public enum FetchKind
{
    /// <summary>The widget: hien tai + ngay.</summary>
    Card,
    /// <summary>Man hinh Thoi tiet: hien tai + gio + ngay.</summary>
    Detail,
    /// <summary>Nut "Kiem tra key": 1 request nho nhat.</summary>
    KeyTest,
}

/// <summary>Metrics chi Open-Meteo dung (chon bien); nha khac luon tra du truong.</summary>
public sealed record WeatherRequest(FetchKind Kind, IReadOnlyCollection<Metric> Metrics)
{
    public static WeatherRequest Detail { get; } = new(FetchKind.Detail, []);
    public static WeatherRequest KeyTest { get; } = new(FetchKind.KeyTest, []);
}

/// <summary>FetchedAt != null khi du lieu lay tu ban luu cua chinh nha do (MET: khong hoi lai trong 3 gio).</summary>
public sealed record ProviderData(WeatherSnapshot Weather, DateTimeOffset? FetchedAt = null);

/// <summary>
/// 1 nha cung cap thoi tiet. Tra du lieu da quy ve °C, km/h, hPa, met, %, ma WMO noi bo.
/// Truong nha do khong co -> null, khong tu suy ra. Loi -> ProviderApiException / HttpRequestException / JsonException.
/// </summary>
public interface IWeatherProvider
{
    ProviderInfo Info { get; }

    /// <summary>So dia diem toi da trong 1 lan goi FetchAsync (Open-Meteo gop duoc, nha khac 1).</summary>
    int MaxPlacesPerFetch { get; }

    /// <summary>Tra dung 1 phan tu cho moi dia diem, cung thu tu.</summary>
    Task<IReadOnlyList<ProviderData>> FetchAsync(IReadOnlyList<Place> places, WeatherRequest request, CancellationToken cancellationToken);
}

public enum RejectReason { Other, BadKey, MissingKey, QuotaExceeded, AppCapReached }

/// <summary>Nha cung cap tu choi request (HTTP 4xx), hoac app khong gui (thieu key, cham tran tu dat).</summary>
public class ProviderApiException(int statusCode, RejectReason kind, string message) : Exception(message)
{
    public ProviderApiException(int statusCode, RejectReason kind, LocalText text) : this(statusCode, kind, text.ToString()) => Text = text;

    /// <summary>null = Message la nguyen van cua may chu, khong dich.</summary>
    public LocalText? Text { get; }

    public int StatusCode { get; } = statusCode;
    public RejectReason Kind { get; } = kind;

    /// <summary>Loi se lap lai voi moi dia diem -> khong hoi tiep cac dia diem con lai.</summary>
    public bool AffectsEveryPlace => Kind != RejectReason.Other;
}

internal static class ProviderHttp
{
    public static bool IsTransient(Exception ex, CancellationToken ct) =>
        ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested);

    /// <summary>
    /// GET + toi da 1 lan thu lai cho loi tam thoi (mang, timeout, 5xx). 4xx la request sai -> khong thu lai.
    /// newRequest chay lai o moi lan gui (noi dem luot / kiem tran).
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

/// <summary>Doc JSON chiu loi tung truong: thieu / null / sai kieu -> null.</summary>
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

    /// <summary>0..1 -> phan tram.</summary>
    public static int? Percent(double? fraction) => Round(fraction * 100);

    public static double Must(double? value, string name) => value ?? throw new JsonException($"Missing required field '{name}'.");

    public static JsonElement Must(JsonElement? value, string name) => value ?? throw new JsonException($"Missing required block '{name}'.");

    public static DateTimeOffset? Time(this JsonElement? e, string name) =>
        DateTimeOffset.TryParse(e.Str(name), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) ? t : null;

    /// <summary>Mui gio bat buoc phai tim thay: sai mui gio la sai ngay cua ca du bao.</summary>
    public static PlaceZone Zone(string? id, DateTimeOffset at, double? offsetSeconds = null)
    {
        if (id is { Length: > 0 } && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var tz))
            return new PlaceZone(id, (int)tz.GetUtcOffset(at).TotalSeconds);
        if (id is { Length: > 0 } && offsetSeconds is { } s) return new PlaceZone(id, (int)s);
        throw new JsonException("The time zone of the place is unknown.");
    }
}
