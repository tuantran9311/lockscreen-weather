using System.Globalization;
using System.Text.Json;

namespace LockscreenWeather.Core;

/// <summary>
/// Common part of the providers that need a key: 1 place at a time, nothing is sent without a key.
/// Error messages NEVER contain what the server returned: an error body may repeat the key.
/// </summary>
public abstract class KeyedProvider(HttpClient http, string? key, TimeProvider time, string id) : IWeatherProvider
{
    protected const double MsToKmh = 3.6;

    public ProviderInfo Info { get; } = ProviderCatalog.Get(id);
    public int MaxPlacesPerFetch => 1;
    protected string Key => key!;
    protected DateTimeOffset Now => time.GetUtcNow();

    public async Task<IReadOnlyList<ProviderData>> FetchAsync(IReadOnlyList<Place> places, WeatherRequest request, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(key))
            throw new ProviderApiException(0, RejectReason.MissingKey, new LocalText("Error.MissingKey", Info.Name));
        return [new ProviderData(await FetchOneAsync(places.Single(), request.Kind, ct))];
    }

    protected abstract Task<WeatherSnapshot> FetchOneAsync(Place place, FetchKind kind, CancellationToken ct);

    /// <summary>Runs before EVERY request that is sent (including the retry).</summary>
    protected virtual void BeforeSend() { }

    protected virtual RejectReason Classify(int status, string body) => status switch
    {
        401 or 403 => RejectReason.BadKey,
        429 => RejectReason.QuotaExceeded,
        _ => RejectReason.Other,
    };

    protected async Task<JsonElement?> GetJsonAsync(string url, CancellationToken ct, bool keyInHeader = false)
    {
        string body = await ProviderHttp.GetAsync(http, () =>
        {
            BeforeSend();
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (keyInHeader) request.Headers.TryAddWithoutValidation("apikey", Key);
            return request;
        }, Reject, ct);
        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.Clone();
    }

    private ProviderApiException Reject(int status, string body)
    {
        var kind = Classify(status, body);
        return new ProviderApiException(status, kind, new LocalText(kind switch
        {
            RejectReason.BadKey => "Error.BadKey",
            RejectReason.QuotaExceeded => "Error.Quota",
            _ => "Error.Rejected",
        }, Info.Name, status));
    }

    protected string EscapedKey => Uri.EscapeDataString(Key);
    protected static string At(Place p) => $"{ProviderHttp.Coord(p.Latitude)},{ProviderHttp.Coord(p.Longitude)}";
    protected static DateOnly DateOf(DateTimeOffset local) => DateOnly.FromDateTime(local.DateTime);

    protected IReadOnlyList<HourlyForecast> Upcoming(IEnumerable<HourlyForecast?> hours) =>
        hours.OfType<HourlyForecast>().Where(h => h.Time.AddHours(1) > Now).Take(48).ToList();
}

/// <summary>https://www.weatherapi.com/docs/</summary>
public sealed class WeatherApiProvider(HttpClient http, string? key, TimeProvider time) : KeyedProvider(http, key, time, ProviderCatalog.WeatherApi)
{
    protected override async Task<WeatherSnapshot> FetchOneAsync(Place place, FetchKind kind, CancellationToken ct)
    {
        var root = await GetJsonAsync($"{Info.ApiBase}forecast.json?key={EscapedKey}&q={At(place)}&days={(kind == FetchKind.KeyTest ? 1 : Info.DailyDays)}&aqi=no&alerts=no", ct);
        var zone = JsonRead.Zone(root.Obj("location").Str("tz_id"), Now);
        JsonElement? c = JsonRead.Must(root.Obj("current"), "current");
        var current = new CurrentConditions(
            zone.FromUnix((long)JsonRead.Must(c.Num("last_updated_epoch"), "last_updated_epoch")),
            JsonRead.Must(c.Num("temp_c"), "temp_c"),
            c.Num("feelslike_c"),
            ConditionCodes.FromWeatherApi(c.Obj("condition").Int("code")),
            c.Int("humidity"), c.Num("wind_kph"), c.Int("wind_degree"), c.Num("pressure_mb"), c.Num("uv"),
            Flag(c.Int("is_day")), c.Num("gust_kph"), c.Num("dewpoint_c"), c.Num("vis_km") * 1000);

        var days = new List<DailyForecast>();
        var hours = new List<HourlyForecast?>();
        foreach (var d in root.Obj("forecast").Items("forecastday"))
        {
            if (!DateOnly.TryParseExact(d.Str("date"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) continue;
            var day = d.Obj("day");
            var astro = d.Obj("astro");
            days.Add(new DailyForecast(date, day.Num("maxtemp_c"), day.Num("mintemp_c"),
                Larger(day.Int("daily_chance_of_rain"), day.Int("daily_chance_of_snow")),
                Clock(date, astro.Str("sunrise"), zone), Clock(date, astro.Str("sunset"), zone),
                ConditionCodes.FromWeatherApi(day.Obj("condition").Int("code")), day.Num("uv")));
            hours.AddRange(d.Items("hour").Select(h => h.Num("time_epoch") is { } t
                ? new HourlyForecast(zone.FromUnix((long)t), h.Num("temp_c"), Larger(h.Int("chance_of_rain"), h.Int("chance_of_snow")),
                    ConditionCodes.FromWeatherApi(h.Obj("condition").Int("code")), Flag(h.Int("is_day")))
                : null));
        }
        return new WeatherSnapshot(zone.TimeZoneId, zone.FallbackOffsetSeconds, current, days, Upcoming(hours));
    }

    // 403 + code 2007 = monthly calls used up, not a wrong key.
    protected override RejectReason Classify(int status, string body)
    {
        int? code = null;
        try
        {
            using var doc = JsonDocument.Parse(body);
            code = ((JsonElement?)doc.RootElement).Obj("error").Int("code");
        }
        catch (JsonException)
        {
        }
        return code switch
        {
            2007 => RejectReason.QuotaExceeded,
            1002 or 2006 or 2008 or 2009 => RejectReason.BadKey,
            _ => base.Classify(status, body),
        };
    }

    private static bool? Flag(int? v) => v is { } x ? x != 0 : null;
    private static int? Larger(int? a, int? b) => a is null ? b : b is null ? a : Math.Max(a.Value, b.Value);

    // "06:50 AM" in the time of the place; "No sunrise" -> null.
    private static DateTimeOffset? Clock(DateOnly date, string? text, PlaceZone zone)
    {
        if (!TimeOnly.TryParseExact(text, "hh:mm tt", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) return null;
        var local = date.ToDateTime(t);
        var offset = TimeZoneInfo.TryFindSystemTimeZoneById(zone.TimeZoneId, out var tz)
            ? tz.GetUtcOffset(local) : TimeSpan.FromSeconds(zone.FallbackOffsetSeconds);
        return new DateTimeOffset(local, offset);
    }
}

/// <summary>
/// One Call API 4.0: https://openweathermap.org/api/one-call-4. 1 request per block: card = 2, details = 3.
/// tryTakeCall: hard limit of the app (more than 1,000/day is charged) - false means do NOT send.
/// </summary>
public sealed class OpenWeatherProvider(HttpClient http, string? key, TimeProvider time, Func<bool> tryTakeCall)
    : KeyedProvider(http, key, time, ProviderCatalog.OpenWeather)
{
    protected override void BeforeSend()
    {
        if (!tryTakeCall())
            throw new ProviderApiException(0, RejectReason.AppCapReached,
                new LocalText("Error.Cap", ProviderCatalog.OpenWeatherDailyCap));
    }

    protected override async Task<WeatherSnapshot> FetchOneAsync(Place place, FetchKind kind, CancellationToken ct)
    {
        var root = await GetJsonAsync(Url("current", place), ct);
        var zone = JsonRead.Zone(root.Str("timezone"), Now, root.Num("timezone_offset"));
        JsonElement? c = JsonRead.Must(root.Items("data").FirstOrDefault(), "data");
        var (code, isDay) = Condition(c);
        var current = new CurrentConditions(
            zone.FromUnix((long)JsonRead.Must(c.Num("dt"), "dt")), JsonRead.Must(c.Num("temp"), "temp"), c.Num("feels_like"), code,
            c.Int("humidity"), c.Num("wind_speed") * MsToKmh, c.Int("wind_deg"), c.Num("pressure"), c.Num("uvi"), isDay,
            c.Num("wind_gust") * MsToKmh, c.Num("dew_point"), c.Num("visibility"));
        if (kind == FetchKind.KeyTest) return new WeatherSnapshot(zone.TimeZoneId, zone.FallbackOffsetSeconds, current, [], []);

        var daily = await GetJsonAsync(Url("timeline/1day", place), ct);
        var days = daily.Items("data").Where(d => d.Num("dt") is not null).Select(d => new DailyForecast(
            DateOf(zone.FromUnix((long)d.Num("dt")!.Value)), d.Obj("temp").Num("max"), d.Obj("temp").Num("min"), JsonRead.Percent(d.Num("pop")),
            Unix(d, "sunrise", zone), Unix(d, "sunset", zone), Condition(d).Code, d.Num("uvi"))).ToList();

        IReadOnlyList<HourlyForecast> hours = [];
        if (kind == FetchKind.Detail)
        {
            // 1 page = at most 20 hours; the next page is another charged call -> not fetched.
            var hourly = await GetJsonAsync(Url("timeline/1h", place), ct);
            hours = Upcoming(hourly.Items("data").Select(h => h.Num("dt") is { } t
                ? new HourlyForecast(zone.FromUnix((long)t), h.Num("temp"), JsonRead.Percent(h.Num("pop")), Condition(h).Code, Condition(h).IsDay)
                : null));
        }
        return new WeatherSnapshot(zone.TimeZoneId, zone.FallbackOffsetSeconds, current, days, hours);
    }

    private string Url(string endpoint, Place p) =>
        $"{Info.ApiBase}{endpoint}?lat={ProviderHttp.Coord(p.Latitude)}&lon={ProviderHttp.Coord(p.Longitude)}&units=metric&appid={EscapedKey}";

    private static DateTimeOffset? Unix(JsonElement? e, string name, PlaceZone zone) => e.Num(name) is { } t and > 0 ? zone.FromUnix((long)t) : null;

    private static (int Code, bool? IsDay) Condition(JsonElement? e)
    {
        var w = e.Items("weather").FirstOrDefault();
        string? icon = w.Str("icon"); // "01d" / "01n"
        return (ConditionCodes.FromOpenWeather(w.Int("id")), icon is null ? null : icon.EndsWith('d') ? true : icon.EndsWith('n') ? false : null);
    }
}

/// <summary>https://www.visualcrossing.com/resources/documentation/weather-api/timeline-weather-api/</summary>
public sealed class VisualCrossingProvider(HttpClient http, string? key, TimeProvider time) : KeyedProvider(http, key, time, ProviderCatalog.VisualCrossing)
{
    protected override async Task<WeatherSnapshot> FetchOneAsync(Place place, FetchKind kind, CancellationToken ct)
    {
        string include = kind switch { FetchKind.Detail => "current,days,hours", FetchKind.KeyTest => "current", _ => "current,days" };
        var root = await GetJsonAsync($"{Info.ApiBase}{At(place)}?unitGroup=metric&iconSet=icons2&include={include}&key={EscapedKey}", ct);
        var zone = JsonRead.Zone(root.Str("timezone"), Now, root.Num("tzoffset") * 3600);
        JsonElement? c = JsonRead.Must(root.Obj("currentConditions"), "currentConditions");
        var current = new CurrentConditions(
            zone.FromUnix((long)JsonRead.Must(c.Num("datetimeEpoch"), "datetimeEpoch")), JsonRead.Must(c.Num("temp"), "temp"), c.Num("feelslike"),
            Code(c), c.Int("humidity"), c.Num("windspeed"), c.Int("winddir"), c.Num("pressure"), c.Num("uvindex"),
            ConditionCodes.IsDayFromSuffix(c.Str("icon")), c.Num("windgust"), c.Num("dew"), c.Num("visibility") * 1000);

        var days = new List<DailyForecast>();
        var hours = new List<HourlyForecast?>();
        foreach (var d in root.Items("days"))
        {
            if (d.Num("datetimeEpoch") is not { } t) continue;
            days.Add(new DailyForecast(DateOf(zone.FromUnix((long)t)), d.Num("tempmax"), d.Num("tempmin"), d.Int("precipprob"),
                Unix(d, "sunriseEpoch", zone), Unix(d, "sunsetEpoch", zone),
                // Daily: "precip" is the total of the whole day, not mm/h -> not used to judge the intensity.
                ConditionCodes.FromIcon(d.Str("icon"), null, d.Num("cloudcover")), d.Num("uvindex")));
            hours.AddRange(d.Items("hours").Select(h => h.Num("datetimeEpoch") is { } ht
                ? new HourlyForecast(zone.FromUnix((long)ht), h.Num("temp"), h.Int("precipprob"), Code(h), ConditionCodes.IsDayFromSuffix(h.Str("icon")))
                : null));
        }
        return new WeatherSnapshot(zone.TimeZoneId, zone.FallbackOffsetSeconds, current, days, Upcoming(hours));
    }

    private static int Code(JsonElement? e) => ConditionCodes.FromIcon(e.Str("icon"), e.Num("precip"), e.Num("cloudcover"));
    private static DateTimeOffset? Unix(JsonElement? e, string name, PlaceZone zone) => e.Num(name) is { } t ? zone.FromUnix((long)t) : null;
}

/// <summary>https://docs.tomorrow.io/reference/weather-forecast. Returns no time zone -> the stored time zone of the place is used.</summary>
public sealed class TomorrowProvider(HttpClient http, string? key, TimeProvider time) : KeyedProvider(http, key, time, ProviderCatalog.Tomorrow)
{
    protected override async Task<WeatherSnapshot> FetchOneAsync(Place place, FetchKind kind, CancellationToken ct)
    {
        // Before spending a call: without a time zone the daily forecast would be wrong. The key test needs no time zone.
        var zone = JsonRead.Zone(kind == FetchKind.KeyTest ? place.TimeZone ?? "UTC" : place.TimeZone, Now);
        var root = await GetJsonAsync($"{Info.ApiBase}realtime?location={At(place)}&units=metric", ct, keyInHeader: true);
        var data = root.Obj("data");
        JsonElement? v = JsonRead.Must(data.Obj("values"), "data.values");
        var current = new CurrentConditions(
            zone.ToLocal(data.Time("time") ?? throw new JsonException("Missing required field 'data.time'.")),
            JsonRead.Must(v.Num("temperature"), "temperature"), v.Num("temperatureApparent"), ConditionCodes.FromTomorrow(v.Int("weatherCode")),
            v.Int("humidity"), v.Num("windSpeed") * MsToKmh, v.Int("windDirection"), v.Num("pressureSeaLevel"), v.Num("uvIndex"),
            null, v.Num("windGust") * MsToKmh, v.Num("dewPoint"), v.Num("visibility") * 1000);
        if (kind == FetchKind.KeyTest) return new WeatherSnapshot(zone.TimeZoneId, zone.FallbackOffsetSeconds, current, [], []);

        // Without "timesteps" = hourly and daily both come in 1 call.
        string steps = kind == FetchKind.Detail ? "" : "&timesteps=1d";
        var timelines = (await GetJsonAsync($"{Info.ApiBase}forecast?location={At(place)}&units=metric{steps}", ct, keyInHeader: true)).Obj("timelines");
        var days = new List<DailyForecast>();
        foreach (var d in timelines.Items("daily"))
        {
            if (d.Time("time") is not { } t) continue;
            var x = d.Obj("values");
            days.Add(new DailyForecast(DateOf(zone.ToLocal(t)), x.Num("temperatureMax"), x.Num("temperatureMin"), x.Int("precipitationProbabilityMax"),
                x.Time("sunriseTime") is { } rise ? zone.ToLocal(rise) : null, x.Time("sunsetTime") is { } set ? zone.ToLocal(set) : null,
                ConditionCodes.FromTomorrow(x.Int("weatherCodeMax")), x.Num("uvIndexMax")));
        }
        var hours = Upcoming(timelines.Items("hourly").Select(h => h.Time("time") is { } t
            ? new HourlyForecast(zone.ToLocal(t), h.Obj("values").Num("temperature"), h.Obj("values").Int("precipitationProbability"),
                ConditionCodes.FromTomorrow(h.Obj("values").Int("weatherCode")), IsDay(zone.ToLocal(t), days))
            : null));
        return new WeatherSnapshot(zone.TimeZoneId, zone.FallbackOffsetSeconds, current with { IsDay = IsDay(current.ObservedAt, days) }, days, hours);
    }

    private static bool? IsDay(DateTimeOffset at, List<DailyForecast> days) =>
        days.FirstOrDefault(d => d.Date == DateOf(at)) is { Sunrise: { } rise, Sunset: { } set } ? at >= rise && at < set : null;
}

/// <summary>https://docs.pirateweather.net/en/latest/API/. The key is in the "apikey" header, the place for the key in the URL holds dummy text.</summary>
public sealed class PirateWeatherProvider(HttpClient http, string? key, TimeProvider time) : KeyedProvider(http, key, time, ProviderCatalog.PirateWeather)
{
    protected override async Task<WeatherSnapshot> FetchOneAsync(Place place, FetchKind kind, CancellationToken ct)
    {
        string exclude = kind switch { FetchKind.Detail => "minutely,alerts", FetchKind.KeyTest => "minutely,hourly,daily,alerts", _ => "minutely,hourly,alerts" };
        var root = await GetJsonAsync($"{Info.ApiBase}key-in-header/{At(place)}?units=ca&exclude={exclude}", ct, keyInHeader: true);
        var zone = JsonRead.Zone(root.Str("timezone"), Now, root.Num("offset") * 3600);
        JsonElement? c = JsonRead.Must(root.Obj("currently"), "currently");
        var current = new CurrentConditions(
            zone.FromUnix((long)JsonRead.Must(c.Num("time"), "time")), JsonRead.Must(N(c, "temperature"), "temperature"), N(c, "apparentTemperature"),
            Code(c), JsonRead.Percent(N(c, "humidity")), N(c, "windSpeed"), JsonRead.Round(N(c, "windBearing")), N(c, "pressure"), N(c, "uvIndex"),
            ConditionCodes.IsDayFromSuffix(c.Str("icon")), N(c, "windGust"), N(c, "dewPoint"), N(c, "visibility") * 1000);
        var days = root.Obj("daily").Items("data").Where(d => N(d, "time") is not null).Select(d => new DailyForecast(
            DateOf(zone.FromUnix((long)d.Num("time")!.Value)), N(d, "temperatureMax"), N(d, "temperatureMin"), JsonRead.Percent(N(d, "precipProbability")),
            N(d, "sunriseTime") is { } rise ? zone.FromUnix((long)rise) : null, N(d, "sunsetTime") is { } set ? zone.FromUnix((long)set) : null,
            Code(d), N(d, "uvIndex"))).ToList();
        var hours = Upcoming(root.Obj("hourly").Items("data").Select(h => N(h, "time") is { } t
            ? new HourlyForecast(zone.FromUnix((long)t), N(h, "temperature"), JsonRead.Percent(N(h, "precipProbability")), Code(h), ConditionCodes.IsDayFromSuffix(h.Str("icon")))
            : null));
        return new WeatherSnapshot(zone.TimeZoneId, zone.FallbackOffsetSeconds, current, days, hours);
    }

    // Pirate Weather uses -999 for "no data".
    private static double? N(JsonElement? e, string name) => e.Num(name) is { } v && v > -999 ? v : null;
    private static int Code(JsonElement? e) => ConditionCodes.FromIcon(e.Str("icon"), N(e, "precipIntensity"), N(e, "cloudCover") * 100);
}
