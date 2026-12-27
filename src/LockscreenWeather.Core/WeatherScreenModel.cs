using System.Globalization;

namespace LockscreenWeather.Core;

/// <summary>Data status of the Weather screen (same rule as the card: Stale = older than 2 x interval).</summary>
// AppError was added at the END: unexpected error of the app, has Try again.
public enum ScreenStatus { Fresh, Stale, Offline, DataError, NoData, AppError }

/// <summary>
/// ALREADY FORMATTED content of the Weather screen: the UI only assigns texts, the display logic has tests.
/// Every time is in the TIME ZONE OF THE PLACE (like the lock screen card). Language + units follow DisplaySettings.
/// Field / item without data = null / not in the list (tolerates errors field by field, makes up no numbers).
/// </summary>
public sealed record WeatherScreen(
    string PlaceName,
    ScreenStatus Status,
    // Status label for the InfoBar ("Old data · 17:30", "Offline · data 17:30"...); null when the data is fresh.
    string? StatusText,
    // Original error reason (e.g. the reason returned by Open-Meteo for a 4xx); null when there is no error.
    string? ErrorDetail,
    // "Updated 17:30"; null when there is no data yet.
    string? UpdatedText,
    // "Bangkok time" when the time zone of the place differs from that of the PC; null if they are the same.
    string? ZoneNote,
    ScreenCurrent? Current,
    IReadOnlyList<ScreenChip> Chips,
    IReadOnlyList<ScreenHour> Hours,
    IReadOnlyList<ScreenDay> Days,
    ScreenSun? Sun,
    // show the Try again button? Only when another try MAY succeed - network error/timeout/5xx, or never
    // fetched. A data error (4xx, broken 200) is deterministic: another try fails again and costs 2.3 calls -> hidden (Refresh is still there).
    bool CanRetry = false,
    UiLanguage Language = UiLanguage.English);

/// <summary>Current block: large number + unit split off ("19" + "°C"), condition, summary line (feels like · high · low).</summary>
public sealed record ScreenCurrent(string Number, string Unit, string Condition, int WeatherCode, bool? IsDay, string? Summary);

public sealed record ScreenChip(string Label, string Value);

/// <summary>1 column of the hourly forecast. Label = "Screen.Now" for the hour in progress, otherwise "HH:00".</summary>
public sealed record ScreenHour(string Label, string? Temperature, string? Rain, int? WeatherCode, bool? IsDay);

/// <summary>
/// 1 row of the daily forecast. BarStart/BarEnd: position of low/high on the temperature range bar (0..1) relative to
/// the min/max of all days on screen; null when high or low is missing.
/// </summary>
// IsToday: the UI makes today's row bold without comparing the label text "Today".
public sealed record ScreenDay(string Label, int? WeatherCode, string? Rain, string? Low, string? High, double? BarStart, double? BarEnd, bool IsToday = false);

public sealed record ScreenSun(string Sunrise, string Sunset, string DayLength);

public static class WeatherScreenModel
{
    // Same numbers as the detail request (1 single place: WeatherService) - changing one side does not silently cut the screen.
    public const int MaxHours = WeatherService.DetailForecastHours;
    public const int MaxDays = WeatherService.DetailForecastDays;

    /// <param name="machineZone">Time zone of the PC (for the note "{place} time" when it differs); null = TimeZoneInfo.Local.</param>
    public static WeatherScreen Build(
        PlaceWeatherResult result, PlaceConfig place, DisplaySettings display, DateTimeOffset now, TimeSpan refreshInterval, TimeZoneInfo? machineZone = null)
    {
        result = result.WithoutExpired(now);
        var (language, units) = display;
        string Text(string key, params object[] args) => Strings.Get(language, key, args);
        string? error = result.ErrorText?.In(language) ?? result.Error;
        if (result.Weather is null || result.FetchedAt is null)
            return new WeatherScreen(place.DisplayName, ScreenStatus.NoData,
                // Offline / Data error (4xx) stay separate, even when there has never been any data.
                // Broken 200 data is also a "data error" (RefreshFailure.IsDataError, shared with the card).
                result.Failure is RefreshFailure.None or RefreshFailure.MissingKey ? Text("Screen.NoData")
                : result.Failure.Classify() switch
                {
                    FailureClass.DataError => Text("Screen.NoDataDataError"),
                    FailureClass.AppError => Text("Screen.NoDataAppError"),
                    _ => Text("Screen.NoDataOffline"),
                },
                error, null, null, null, [], [], [], null,
                CanRetry: !result.Failure.IsDataError(), Language: language);

        var w = result.Weather;
        var unit = units.Temperature;
        var zone = new PlaceZone(w.TimeZoneId, w.UtcOffsetSeconds);
        var localNow = zone.ToLocal(now);
        string dataTime = DisplayFormat.Clock(zone.ToLocal(result.FetchedAt.Value));

        var status =
            result.Freshness == Freshness.FromCache
                ? result.Failure.Classify() switch
                {
                    FailureClass.DataError => ScreenStatus.DataError,
                    FailureClass.AppError => ScreenStatus.AppError,
                    _ => ScreenStatus.Offline,
                }
            : now - result.FetchedAt.Value > 2 * refreshInterval ? ScreenStatus.Stale
            : ScreenStatus.Fresh;
        string? statusText = status switch
        {
            ScreenStatus.Stale => Text("Screen.Stale", dataTime),
            ScreenStatus.Offline => Text("Card.Offline", dataTime),
            ScreenStatus.DataError => Text("Card.DataError", dataTime),
            ScreenStatus.AppError => Text("Card.AppError", dataTime),
            _ => null,
        };

        var mz = machineZone ?? TimeZoneInfo.Local;
        string? zoneNote = localNow.Offset == mz.GetUtcOffset(now) ? null : Text("Screen.Zone", place.DisplayName);

        // EXACT DAY MATCH (not the nearest day like DayFor): a cache several days old must not show the numbers of another day
        // under the label "today" -> if today is missing, the items of the day are hidden.
        var todayDate = DateOnly.FromDateTime(localNow.DateTime);
        var today = w.Days.FirstOrDefault(d => d.Date == todayDate);
        var c = w.Current;
        var current = new ScreenCurrent(
            DisplayFormat.Round(DisplayFormat.Convert(c.Temperature, unit)).ToString(CultureInfo.InvariantCulture),
            Text(unit == TemperatureUnit.Fahrenheit ? "Unit.F" : "Unit.C"),
            WeatherCodes.Describe(c.WeatherCode, language),
            c.WeatherCode,
            c.IsDay,
            JoinOrNull(
                c.ApparentTemperature is { } fl ? Text("Card.FeelsLike", DisplayFormat.Degrees(fl, unit)) : null,
                today?.TemperatureMax is { } hi ? Text("Screen.High", DisplayFormat.Degrees(hi, unit)) : null,
                today?.TemperatureMin is { } lo ? Text("Screen.Low", DisplayFormat.Degrees(lo, unit)) : null));

        return new WeatherScreen(
            place.DisplayName, status, statusText, status == ScreenStatus.Fresh ? null : error,
            Text("Card.Updated", dataTime), zoneNote, current,
            Chips(c, today, display), Hours(w, localNow, display), Days(w, localNow, display), Sun(today, language),
            // Same rule as the NoData branch (!IsDataError): Offline / App error = FromCache and not a data error.
            CanRetry: status is ScreenStatus.Offline or ScreenStatus.AppError, Language: language);
    }

    private static List<ScreenChip> Chips(CurrentConditions c, DailyForecast? today, DisplaySettings display)
    {
        var (language, units) = display;
        string Text(string key, params object[] args) => Strings.Get(language, key, args);
        var chips = new List<ScreenChip>();
        void Add(string key, string value) => chips.Add(new(Text(key), value));
        if (c.RelativeHumidity is { } h) Add("Screen.Humidity", Text("Unit.Percent", h));
        if (c.WindSpeedKmh is { } kmh)
        {
            // Form "12 km/h NE (gusts 25)".
            string value = DisplayFormat.Wind(kmh, units.Wind, language);
            if (c.WindDirectionDegrees is { } deg) value += " " + DisplayFormat.Compass(deg, language);
            if (c.WindGustsKmh is { } gust) value = Text("Screen.Gust", value, DisplayFormat.Round(DisplayFormat.ConvertWind(gust, units.Wind)));
            Add("Screen.Wind", value);
        }
        if (c.PressureHpa is { } p) Add("Screen.Pressure", DisplayFormat.Pressure(p, units.Pressure, language));
        // Form "6 (max 9)"; if the current index is missing, only "max 9" remains.
        string? uvMax = today?.UvIndexMax is { } m ? Text("Screen.UvMax", DisplayFormat.Round(m)) : null;
        if (c.UvIndex is { } u)
            Add("Screen.Uv", uvMax is null ? $"{DisplayFormat.Round(u)}" : $"{DisplayFormat.Round(u)} ({uvMax})");
        else if (uvMax is not null)
            Add("Screen.Uv", uvMax);
        if (c.DewPoint is { } dp) Add("Screen.DewPoint", DisplayFormat.Degrees(dp, units.Temperature));
        if (c.VisibilityMeters is { } vis) Add("Screen.Visibility", DisplayFormat.Distance(vis, units.Distance, language));
        if (today?.PrecipitationProbabilityMax is { } rain) Add("Screen.RainToday", Text("Unit.Percent", rain));
        return chips;
    }

    // From the hour in progress (time + 1h > now), at most 24 columns. Old cache -> fewer columns, nothing made up.
    private static List<ScreenHour> Hours(WeatherSnapshot w, DateTimeOffset localNow, DisplaySettings display) =>
        w.Hourly
            .Where(h => h.Time.AddHours(1) > localNow)
            .Take(MaxHours)
            .Select(h => new ScreenHour(
                h.Time <= localNow ? Strings.Get(display.Language, "Screen.Now") : h.Time.ToString("HH:00", CultureInfo.InvariantCulture),
                h.Temperature is { } t ? DisplayFormat.Degrees(t, display.Units.Temperature) : null,
                h.PrecipitationProbability is { } r ? Strings.Get(display.Language, "Unit.Percent", r) : null,
                h.WeatherCode,
                h.IsDay))
            .ToList();

    private static List<ScreenDay> Days(WeatherSnapshot w, DateTimeOffset localNow, DisplaySettings display)
    {
        var language = display.Language;
        var unit = display.Units.Temperature;
        string[] weekDays = Strings.List(language, "Screen.WeekDays"); // DayOfWeek.Sunday = 0
        string pattern = Strings.Get(language, "Screen.DayPattern");
        // Fixed culture: "/" in the pattern is a slash, not the date separator of each region.
        string Label(DateOnly date) => Strings.Get(language, "Screen.DayLabel", weekDays[(int)date.DayOfWeek], date.ToString(pattern, CultureInfo.InvariantCulture));
        var todayDate = DateOnly.FromDateTime(localNow.DateTime);
        var days = w.Days.Where(d => d.Date >= todayDate).Take(MaxDays).ToList();
        var lows = days.Select(d => d.TemperatureMin).OfType<double>().ToList();
        var highs = days.Select(d => d.TemperatureMax).OfType<double>().ToList();
        double? min = lows.Count > 0 ? lows.Min() : null;
        double? max = highs.Count > 0 ? highs.Max() : null;

        double Position(double t) => max > min ? (t - min!.Value) / (max.Value - min.Value) : 0.5;

        return days.Select(d =>
        {
            bool bar = d is { TemperatureMin: not null, TemperatureMax: not null } && min is not null && max is not null;
            return new ScreenDay(
                d.Date == todayDate ? Strings.Get(language, "Screen.Today") : Label(d.Date),
                d.WeatherCode,
                d.PrecipitationProbabilityMax is { } r ? Strings.Get(language, "Unit.Percent", r) : null,
                d.TemperatureMin is { } lo ? DisplayFormat.Degrees(lo, unit) : null,
                d.TemperatureMax is { } hi ? DisplayFormat.Degrees(hi, unit) : null,
                bar ? Position(d.TemperatureMin!.Value) : null,
                bar ? Position(d.TemperatureMax!.Value) : null,
                d.Date == todayDate);
        }).ToList();
    }

    private static ScreenSun? Sun(DailyForecast? today, UiLanguage language)
    {
        if (today is not { Sunrise: { } rise, Sunset: { } set } || set <= rise) return null;
        var length = set - rise;
        return new ScreenSun(DisplayFormat.Clock(rise), DisplayFormat.Clock(set),
            Strings.Get(language, "Screen.DayLength", (int)length.TotalHours, length.Minutes));
    }

    private static string? JoinOrNull(params string?[] parts)
    {
        var present = parts.OfType<string>().ToList();
        return present.Count == 0 ? null : string.Join(" · ", present);
    }
}
