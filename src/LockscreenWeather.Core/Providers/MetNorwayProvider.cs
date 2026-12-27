using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LockscreenWeather.Core;

/// <summary>
/// MET Norway Locationforecast 2.0 + Sunrise 3.0 - used only as the backup of Open-Meteo.
/// Terms (https://api.met.no/doc/TermsOfService): User-Agent with contact, coordinates with at most 4 decimals, respect Expires /
/// If-Modified-Since, do not ask for the same place again too soon. The original response is stored in folder (shared by both processes) to keep
/// the 3 hours in between; the "current" values are read again from the stored copy for the hour in progress.
/// </summary>
public sealed class MetNorwayProvider(HttpClient http, string userAgent, string folder, TimeProvider time) : IWeatherProvider
{
    public static readonly TimeSpan MinInterval = TimeSpan.FromHours(3);
    private const double MsToKmh = 3.6;

    public ProviderInfo Info => ProviderCatalog.Get(ProviderCatalog.MetNorway);
    public int MaxPlacesPerFetch => 1;

    private sealed record Stored(DateTimeOffset FetchedAt, DateTimeOffset NotBefore, string? LastModified, string Body);

    public async Task<IReadOnlyList<ProviderData>> FetchAsync(IReadOnlyList<Place> places, WeatherRequest request, CancellationToken ct)
    {
        var place = places.Single();
        var now = time.GetUtcNow();
        var zone = JsonRead.Zone(place.TimeZone, now);
        string at = $"lat={Coord(place.Latitude)}&lon={Coord(place.Longitude)}";

        var forecast = await GetAsync($"locationforecast/2.0/complete?{at}", body => Parse(body, zone, now), MinInterval, ct);
        var snapshot = Parse(forecast.Body, zone, now);

        if (request.Kind == FetchKind.Detail || request.Metrics.Contains(Metric.SunriseSunset))
            snapshot = await WithSunAsync(snapshot, at, zone, now, ct);
        return [new ProviderData(snapshot, forecast.FetchedAt)];
    }

    private static string Coord(double v) => Math.Round(v, 4).ToString("0.####", CultureInfo.InvariantCulture);

    // Sunrise/sunset today. An error here does not lose the forecast: only the sun item is missing.
    private async Task<WeatherSnapshot> WithSunAsync(WeatherSnapshot w, string at, PlaceZone zone, DateTimeOffset now, CancellationToken ct)
    {
        var local = zone.ToLocal(now);
        var today = DateOnly.FromDateTime(local.DateTime);
        string offset = Uri.EscapeDataString(local.ToString("zzz", CultureInfo.InvariantCulture));
        try
        {
            var stored = await GetAsync($"sunrise/3.0/sun?{at}&date={today:yyyy-MM-dd}&offset={offset}", body => JsonDocument.Parse(body).Dispose(), TimeSpan.FromHours(24), ct);
            using var doc = JsonDocument.Parse(stored.Body);
            var p = ((JsonElement?)doc.RootElement).Obj("properties");
            DateTimeOffset? rise = p.Obj("sunrise").Time("time"), set = p.Obj("sunset").Time("time");
            return w with
            {
                Days = w.Days.Select(d => d.Date == today
                    ? d with { Sunrise = rise is { } r ? zone.ToLocal(r) : null, Sunset = set is { } s ? zone.ToLocal(s) : null } : d).ToList(),
            };
        }
        catch (Exception ex) when (ex is ProviderApiException or JsonException || ProviderHttp.IsTransient(ex, ct))
        {
            return w;
        }
    }

    private async Task<Stored> GetAsync(string pathAndQuery, Action<string> validate, TimeSpan minInterval, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        string file = Path.Combine(folder, "met-" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(pathAndQuery)), 0, 12) + ".json");
        string blockFile = Path.Combine(folder, "met-blocked.json");
        var stored = Load(file);
        if (stored is not null && now < stored.NotBefore) return stored;
        if (Load(blockFile) is { } block && now < block.NotBefore) throw Rejected(429);

        using var request = new HttpRequestMessage(HttpMethod.Get, Info.ApiBase + pathAndQuery);
        request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        if (stored?.LastModified is { } since) request.Headers.TryAddWithoutValidation("If-Modified-Since", since);
        using var response = await http.SendAsync(request, ct);
        int status = (int)response.StatusCode;
        // 429 = overloaded, 403 = blocked: stop, do not retry at once.
        if (status is 429 or 403) Save(blockFile, new Stored(now, now + MinInterval, null, ""));
        if (status is >= 400 and < 500) throw Rejected(status);

        var expires = response.Content.Headers.Expires ?? now;
        var notBefore = expires > now + minInterval ? expires : now + minInterval;
        Stored fresh;
        if (response.StatusCode == HttpStatusCode.NotModified && stored is not null)
        {
            fresh = stored with { FetchedAt = now, NotBefore = notBefore };
        }
        else
        {
            response.EnsureSuccessStatusCode();
            string body = await response.Content.ReadAsStringAsync(ct);
            validate(body); // do not store a broken copy: it would be reused for 3 hours
            string? modified = response.Content.Headers.TryGetValues("Last-Modified", out var v) ? v.FirstOrDefault() : null;
            fresh = new Stored(now, notBefore, modified, body);
        }
        Save(file, fresh);
        return fresh;
    }

    private static ProviderApiException Rejected(int status) =>
        new(status, status == 429 ? RejectReason.QuotaExceeded : RejectReason.Other, $"MET Norway HTTP {status}.");

    private static Stored? Load(string file)
    {
        try { return JsonSerializer.Deserialize<Stored>(File.ReadAllText(file)) is { Body: not null } s ? s : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    private static void Save(string file, Stored entry)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            string tmp = $"{file}.{Guid.NewGuid():N}.tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(entry));
            File.Move(tmp, file, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    // ---- Reading the data ----

    private sealed record Step(DateTimeOffset Time, JsonElement? Instant, JsonElement? Next1, JsonElement? Next6, JsonElement? Next12);

    internal static WeatherSnapshot Parse(string body, PlaceZone zone, DateTimeOffset now)
    {
        using var doc = JsonDocument.Parse(body);
        var steps = ((JsonElement?)doc.RootElement).Obj("properties").Items("timeseries")
            .Where(s => s.Time("time") is not null)
            .Select(s => new Step(zone.ToLocal(s.Time("time")!.Value), s.Obj("data").Obj("instant").Obj("details"),
                s.Obj("data").Obj("next_1_hours"), s.Obj("data").Obj("next_6_hours"), s.Obj("data").Obj("next_12_hours")))
            .OrderBy(s => s.Time).ToList();
        var nowStep = steps.LastOrDefault(s => s.Time <= now) ?? steps.FirstOrDefault() ?? throw new JsonException("Missing 'timeseries'.");
        var c = nowStep.Instant;
        string? symbol = Symbol(nowStep.Next1) ?? Symbol(nowStep.Next6);
        var current = new CurrentConditions(nowStep.Time, JsonRead.Must(c.Num("air_temperature"), "air_temperature"), c.Num("apparent_air_temperature"),
            ConditionCodes.FromMet(symbol), c.Int("relative_humidity"), c.Num("wind_speed") * MsToKmh, c.Int("wind_from_direction"),
            c.Num("air_pressure_at_sea_level"),
            null, // ultraviolet_index_clear_sky is the UV under a clear sky, not the real UV -> left empty
            ConditionCodes.IsDayFromSuffix(symbol), c.Num("wind_speed_of_gust") * MsToKmh, c.Num("dew_point_temperature"), null);

        var hours = steps.Where(s => s.Next1 is not null && s.Time.AddHours(1) > now).Take(48)
            .Select(s => new HourlyForecast(s.Time, s.Instant.Num("air_temperature"), s.Next1.Obj("details").Int("probability_of_precipitation"),
                ConditionCodes.FromMet(Symbol(s.Next1)), ConditionCodes.IsDayFromSuffix(Symbol(s.Next1)))).ToList();

        var days = steps.GroupBy(s => DateOnly.FromDateTime(s.Time.DateTime)).Select(g => Day(g.Key, g.ToList())).ToList();
        return new WeatherSnapshot(zone.TimeZoneId, zone.FallbackOffsetSeconds, current, days, hours);
    }

    // High/low are combined from the times within the day. Incomplete day (today partly over, last day) -> left empty: the combined value would be wrong.
    private static DailyForecast Day(DateOnly date, List<Step> steps)
    {
        bool covered = steps[0].Time.Hour < 6 && steps[^1].Time.Hour >= 18;
        var temps = steps.SelectMany(s => new[]
        {
            s.Instant.Num("air_temperature"),
            // A next-6-hours block counts for this day only if it lies fully within the day.
            s.Time.Hour <= 18 ? s.Next6.Obj("details").Num("air_temperature_max") : null,
            s.Time.Hour <= 18 ? s.Next6.Obj("details").Num("air_temperature_min") : null,
        }).OfType<double>().ToList();
        var chances = steps.Select(s => (s.Next1 ?? s.Next6).Obj("details").Int("probability_of_precipitation")).OfType<int>().ToList();
        // Condition of the day: the 12-hour block that starts closest to 7 a.m.
        string? symbol = steps.Where(s => Symbol(s.Next12) is not null && s.Time.Hour <= 12)
            .OrderBy(s => Math.Abs(s.Time.Hour - 7)).Select(s => Symbol(s.Next12)).FirstOrDefault();
        return new DailyForecast(date, covered && temps.Count > 0 ? temps.Max() : null, covered && temps.Count > 0 ? temps.Min() : null,
            covered && chances.Count > 0 ? chances.Max() : null, null, null, symbol is null ? null : ConditionCodes.FromMet(symbol));
    }

    private static string? Symbol(JsonElement? block) => block.Obj("summary").Str("symbol_code");
}
