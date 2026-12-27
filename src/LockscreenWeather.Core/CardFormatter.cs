namespace LockscreenWeather.Core;

/// <summary>Metrics the user turns on/off for each place.</summary>
public enum Metric
{
    Temperature,
    FeelsLike,
    Condition,
    HighLow,
    Humidity,
    Wind,
    Pressure,
    UvIndex,
    PrecipitationChance,
    HourlyForecast,
    DailyForecast,
    SunriseSunset,
    UpdatedAt,
}

public enum TemperatureUnit { Celsius, Fahrenheit }

public sealed record CardSettings(
    string DisplayName,
    TemperatureUnit Unit,
    UiLanguage Language,
    IReadOnlyList<Metric> EnabledMetrics,
    WindUnit Wind = WindUnit.KilometersPerHour,
    PressureUnit Pressure = PressureUnit.Hectopascal);

public enum CardState
{
    Fresh,
    Stale,
    /// <summary>Refresh failed because of network / timeout / 5xx: "Offline · data HH:mm".</summary>
    Offline,
    /// <summary>4xx or HTTP 200 with broken data: "Data error · data HH:mm".</summary>
    DataError,
    NoData,
    /// <summary>Unexpected error of the app: "App error · data HH:mm".</summary>
    AppError,
}

/// <summary>
/// Content of the small card. There is no clock / date field:
/// the only time is FreshnessText ("Updated HH:mm" / "Stale · HH:mm").
/// </summary>
public sealed record SmallCard(
    string Title,
    string? Temperature,
    string? Condition,
    int? WeatherCode,
    IReadOnlyList<string> Details,
    string? FreshnessText,
    CardState State,
    int OmittedDetails,
    bool? IsDay);

public static class CardFormatter
{
    /// <summary>
    /// Maximum number of details on the small card. Measured on a real lock screen: below the temperature row there is only room for
    /// 2 secondary lines -> 1 detail line + 1 data time line.
    /// </summary>
    public const int MaxSmallDetails = 2;

    // Metrics that are DETAILS (lines in the right column). Priority = order in EnabledMetrics.
    // T, C, U are not details: temperature / condition / data time have their own place.
    private static readonly HashSet<Metric> DetailMetrics =
    [
        Metric.FeelsLike, Metric.HighLow, Metric.Humidity, Metric.Wind, Metric.Pressure,
        Metric.UvIndex, Metric.PrecipitationChance, Metric.SunriseSunset,
        Metric.HourlyForecast, Metric.DailyForecast,
    ];

    // Hourly / daily forecasts do not fit size small: always dropped on the small card.
    private static readonly HashSet<Metric> NotOnSmall = [Metric.HourlyForecast, Metric.DailyForecast];

    /// <summary>
    /// Plan of which details are shown, for the management app (needs no data): in priority order,
    /// the first MaxSmallDetails items are shown, the following ones are "no room on the small card, will not be shown".
    /// (An item without data at display time gives its place to the next one - see Format.)
    /// </summary>
    public static (IReadOnlyList<Metric> Shown, IReadOnlyList<Metric> NotFitting) PlanDetails(IEnumerable<Metric> metrics)
    {
        var details = metrics.Where(DetailMetrics.Contains).Distinct().ToList();
        var fitting = details.Where(m => !NotOnSmall.Contains(m)).Take(MaxSmallDetails).ToList();
        return (fitting, details.Where(m => !fitting.Contains(m)).ToList());
    }

    /// <summary>Card for a slot (instance) that has no place assigned yet - do not leave it empty.</summary>
    public static SmallCard NoPlaceForSlot(UiLanguage language) =>
        new("", null, null, null, [], Strings.Get(language, "Card.NoPlace"), CardState.NoData, 0, null);

    /// <summary>
    /// now: time of display; refreshInterval: the refresh interval in effect.
    /// Data older than 2 x interval -> "Stale". Last refresh failed -> "Offline",
    /// except 4xx and HTTP 200 with broken data -> "Data error" (RefreshFailure.IsDataError, shared with the Weather screen).
    /// Never returns an empty card: no data yet -> setup message.
    /// </summary>
    public static SmallCard Format(PlaceWeatherResult result, CardSettings settings, DateTimeOffset now, TimeSpan refreshInterval)
    {
        result = result.WithoutExpired(now);
        string Text(string key, params object[] args) => Strings.Get(settings.Language, key, args);
        if (result.Weather is null || result.FetchedAt is null)
            return new SmallCard(settings.DisplayName, null, null, null, [], Text("Card.NoData"), CardState.NoData, 0, null);

        var w = result.Weather;
        var enabled = settings.EnabledMetrics;
        var zone = new PlaceZone(w.TimeZoneId, w.UtcOffsetSeconds);
        string dataTime = Clock(zone.ToLocal(result.FetchedAt.Value));

        // High/low and sun follow the DISPLAY DAY at the place, not the day of observation (cache kept overnight).
        var day = w.DayFor(DateOnly.FromDateTime(zone.ToLocal(now).DateTime));

        CardState state =
            result.Freshness == Freshness.FromCache
                ? result.Failure.Classify() switch
                {
                    FailureClass.DataError => CardState.DataError,
                    FailureClass.AppError => CardState.AppError,
                    _ => CardState.Offline,
                }
            : now - result.FetchedAt.Value > 2 * refreshInterval ? CardState.Stale
            : CardState.Fresh;
        string? freshness = state switch
        {
            CardState.Offline => Text("Card.Offline", dataTime),
            CardState.DataError => Text("Card.DataError", dataTime),
            CardState.AppError => Text("Card.AppError", dataTime),
            CardState.Stale => Text("Card.Stale", dataTime),
            _ => enabled.Contains(Metric.UpdatedAt) ? Text("Card.Updated", dataTime) : null,
        };

        var wanted = enabled.Where(DetailMetrics.Contains).Distinct().ToList();
        // Missing fields (null) are dropped one by one and do not count as "dropped for lack of room".
        var available = wanted
            .Where(m => !NotOnSmall.Contains(m))
            .Select(m => Detail(m, w, day, settings))
            .OfType<string>()
            .ToList();
        var details = available.Take(MaxSmallDetails).ToList();
        int omitted = wanted.Count(NotOnSmall.Contains) + available.Count - details.Count;

        string unitSuffix = settings.Unit == TemperatureUnit.Fahrenheit ? "F" : "C";
        return new SmallCard(
            settings.DisplayName,
            enabled.Contains(Metric.Temperature) ? $"{Degrees(w.Current.Temperature, settings.Unit)}{unitSuffix}" : null,
            enabled.Contains(Metric.Condition) ? WeatherCodes.DescribeShort(w.Current.WeatherCode, settings.Language) : null,
            w.Current.WeatherCode,
            details,
            freshness,
            state,
            omitted,
            w.Current.IsDay);
    }

    /// <summary>Text of 1 item; null if its data is missing (only that item is dropped, the card stays intact).</summary>
    private static string? Detail(Metric metric, WeatherSnapshot w, DailyForecast? day, CardSettings s)
    {
        string Text(string key, params object[] args) => Strings.Get(s.Language, key, args);
        var c = w.Current;
        return metric switch
        {
            Metric.FeelsLike when c.ApparentTemperature is { } fl => Text("Card.FeelsLike", Degrees(fl, s.Unit)),
            Metric.HighLow when day is { TemperatureMax: { } hi, TemperatureMin: { } lo } =>
                Text("Card.HighLow", Degrees(hi, s.Unit), Degrees(lo, s.Unit)),
            Metric.Humidity when c.RelativeHumidity is { } h => Text("Card.Humidity", h),
            Metric.Wind when c is { WindSpeedKmh: { } kmh, WindDirectionDegrees: { } deg } =>
                Text("Card.Wind", DisplayFormat.Wind(kmh, s.Wind, s.Language), DisplayFormat.Compass(deg, s.Language)),
            Metric.Pressure when c.PressureHpa is { } p => Text("Card.Pressure", DisplayFormat.Pressure(p, s.Pressure, s.Language)),
            Metric.UvIndex when c.UvIndex is { } uv => Text("Card.Uv", DisplayFormat.Round(uv)),
            // Chance of rain = maximum of the displayed day; short label "Rain x%".
            Metric.PrecipitationChance when day?.PrecipitationProbabilityMax is { } rain => Text("Card.Rain", rain),
            Metric.SunriseSunset when day is { Sunrise: { } rise, Sunset: { } set } => Text("Card.Sun", Clock(rise), Clock(set)),
            _ => null,
        };
    }

    // Shared with the Weather screen: see DisplayFormat.
    private static string Degrees(double celsius, TemperatureUnit unit) => DisplayFormat.Degrees(celsius, unit);

    private static string Clock(DateTimeOffset local) => DisplayFormat.Clock(local);
}
