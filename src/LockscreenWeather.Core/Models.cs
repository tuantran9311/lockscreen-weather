namespace LockscreenWeather.Core;

/// <summary>A place whose weather is fetched. The Id is stable and used as the cache key. TimeZone (IANA) is for providers that do not return a time zone.</summary>
public sealed record Place(string Id, double Latitude, double Longitude, string? TimeZone = null);

public enum Freshness
{
    /// <summary>Fetched successfully in this refresh.</summary>
    Fresh,
    /// <summary>The refresh failed; the data is the old cache (the card shows an error label + "data HH:mm").</summary>
    FromCache,
    /// <summary>The refresh failed and there has never been a cache.</summary>
    NoData,
    /// <summary>Read from the cache before any refresh (e.g. when the provider has just started); whether it is "Stale" depends on the age of the data.</summary>
    Stored,
}

/// <summary>Reason why the refresh failed.</summary>
public enum RefreshFailure
{
    None,
    /// <summary>Network error, timeout, HTTP 5xx.</summary>
    Network,
    /// <summary>The provider rejected the request (HTTP 4xx, including a wrong key and a used-up quota), or the app held it back because a limit was reached.</summary>
    ApiRejected,
    /// <summary>HTTP 200, but the response cannot be read or lacks a required field.</summary>
    InvalidResponse,
    /// <summary>Unexpected error of the app itself (internal exception), not a network/data error.</summary>
    AppError,
    /// <summary>The selected provider needs a key and the user has not entered one.</summary>
    MissingKey,
}

/// <summary>Group of status labels for 1 failed refresh (shared by the card and the Weather screen).</summary>
public enum FailureClass
{
    /// <summary>"Offline": network / timeout / 5xx (and FromCache without a known reason).</summary>
    Offline,
    /// <summary>"Data error": 4xx, HTTP 200 with broken data - a deterministic error, trying again fails again.</summary>
    DataError,
    /// <summary>"App error": internal exception of the app - trying again is possible.</summary>
    AppError,
}

public static class RefreshFailureExtensions
{
    /// <summary>
    /// SHARED status rule for the widget card and the Weather screen:
    /// 4xx and HTTP 200 with broken data -> "Data error"; unexpected error of the app -> "App error";
    /// everything else (network/timeout/5xx) -> "Offline".
    /// </summary>
    public static FailureClass Classify(this RefreshFailure failure) => failure switch
    {
        RefreshFailure.ApiRejected or RefreshFailure.InvalidResponse or RefreshFailure.MissingKey => FailureClass.DataError,
        RefreshFailure.AppError => FailureClass.AppError,
        _ => FailureClass.Offline,
    };

    /// <summary>Data error (4xx / broken 200): Try again fails again and costs 2.3 calls -> the screen hides the Try again button.</summary>
    public static bool IsDataError(this RefreshFailure failure) => failure.Classify() == FailureClass.DataError;
}

/// <summary>Refresh result for 1 place. No element is ever missing: a failure also has a result (FromCache/NoData).</summary>
public sealed record PlaceWeatherResult(
    string PlaceId,
    Freshness Freshness,
    WeatherSnapshot? Weather,
    DateTimeOffset? FetchedAt,
    string? Error,
    RefreshFailure Failure = RefreshFailure.None,
    // Provider that supplied this data (credit follows it); null = Open-Meteo.
    string? Provider = null,
    // Translatable version of Error (Error is English / verbatim from the server, for the log); null = show Error.
    LocalText? ErrorText = null)
{
    /// <summary>Past the retention limit in that provider's terms -> treated as no data.</summary>
    public PlaceWeatherResult WithoutExpired(DateTimeOffset now) =>
        FetchedAt is { } at && ProviderCatalog.Get(Provider).MaxCacheAge is { } max && now - at > max
            ? this with { Freshness = Freshness.NoData, Weather = null, FetchedAt = null }
            : this;

    /// <summary>Data currently in the cache, before any refresh (no cache -> NoData).</summary>
    public static PlaceWeatherResult FromStoredCache(string placeId, JsonFileWeatherCache cache)
    {
        var cached = cache.TryLoad(placeId);
        return cached is null
            ? new PlaceWeatherResult(placeId, Freshness.NoData, null, null, null)
            : new PlaceWeatherResult(placeId, Freshness.Stored, cached.Weather, cached.FetchedAt, null, Provider: cached.Provider);
    }
}

/// <summary>Weather data of 1 place. Every time is a DateTimeOffset in the time zone of the place.</summary>
public sealed record WeatherSnapshot(
    string TimeZoneId,
    int UtcOffsetSeconds,
    CurrentConditions Current,
    IReadOnlyList<DailyForecast> Days,
    IReadOnlyList<HourlyForecast> Hourly)
{
    /// <summary>The day (local time of the place) that contains the current observation; null if daily data was not requested.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public DailyForecast? Today => DayFor(DateOnly.FromDateTime(Current.ObservedAt.DateTime));

    /// <summary>The day that matches date (local time); outside the forecast range the nearest day is used; no days at all -> null.</summary>
    public DailyForecast? DayFor(DateOnly date)
    {
        if (Days.Count == 0) return null;
        return Days.FirstOrDefault(d => d.Date == date) ?? (date > Days[^1].Date ? Days[^1] : Days[0]);
    }
}

/// <summary>
/// Temperature °C, wind km/h, pressure hPa (native units of Open-Meteo; units are converted in the formatting layer).
/// Required: ObservedAt, Temperature, WeatherCode. A null field = not requested, or the API returned null/a wrong type.
/// </summary>
public sealed record CurrentConditions(
    DateTimeOffset ObservedAt,
    double Temperature,
    double? ApparentTemperature,
    int WeatherCode,
    int? RelativeHumidity,
    double? WindSpeedKmh,
    int? WindDirectionDegrees,
    double? PressureHpa,
    double? UvIndex,
    bool? IsDay,
    // added at the END, default null -> old callers + old caches still work.
    double? WindGustsKmh = null,
    double? DewPoint = null,
    double? VisibilityMeters = null);

public sealed record DailyForecast(
    DateOnly Date,
    double? TemperatureMax,
    double? TemperatureMin,
    int? PrecipitationProbabilityMax,
    DateTimeOffset? Sunrise,
    DateTimeOffset? Sunset,
    int? WeatherCode = null,
    double? UvIndexMax = null);

public sealed record HourlyForecast(
    DateTimeOffset Time,
    double? Temperature,
    int? PrecipitationProbability,
    int? WeatherCode,
    bool? IsDay = null);
