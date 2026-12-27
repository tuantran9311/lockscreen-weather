using System.Globalization;

namespace LockscreenWeather.Core;

/// <summary>Trang thai du lieu cua man hinh Thoi tiet (cung quy tac voi the: Cu = qua 2 x chu ky).</summary>
// AppError them o CUOI: loi bat ngo cua app, co Thu lai.
public enum ScreenStatus { Fresh, Stale, Offline, DataError, NoData, AppError }

/// <summary>
/// Noi dung DA DINH DANG cua man hinh Thoi tiet: UI chi gan chuoi, logic hien thi co test.
/// Moi moc gio theo MUI GIO DIA DIEM (giong the lock screen). Ngon ngu + don vi theo DisplaySettings.
/// Truong / muc thieu du lieu = null / khong co trong danh sach (chiu loi tung truong, khong bia so).
/// </summary>
public sealed record WeatherScreen(
    string PlaceName,
    ScreenStatus Status,
    // Nhan trang thai cho InfoBar ("Dữ liệu cũ · 17:30", "Mất mạng · dữ liệu 17:30"...); null khi du lieu moi.
    string? StatusText,
    // Ly do loi goc (vd. ly do Open-Meteo tra ve khi 4xx); null khi khong co loi.
    string? ErrorDetail,
    // "Cập nhật 17:30"; null khi chua co du lieu.
    string? UpdatedText,
    // "giờ Bangkok" khi mui gio dia diem khac mui gio may; null neu trung.
    string? ZoneNote,
    ScreenCurrent? Current,
    IReadOnlyList<ScreenChip> Chips,
    IReadOnlyList<ScreenHour> Hours,
    IReadOnlyList<ScreenDay> Days,
    ScreenSun? Sun,
    // hien nut Thu lai? Chi khi bam lai CO THE thanh cong - loi mang/timeout/5xx, hoac chua
    // lay lan nao. Loi du lieu (4xx, 200 hong) la xac dinh: bam lai van loi ma ton 2,3 luot -> an (Lam moi van con).
    bool CanRetry = false,
    UiLanguage Language = UiLanguage.English);

/// <summary>Khoi hien tai: so to + don vi tach rieng ("19" + "°C"), trang thai, dong tom tat (cam nhan · cao · thap).</summary>
public sealed record ScreenCurrent(string Number, string Unit, string Condition, int WeatherCode, bool? IsDay, string? Summary);

public sealed record ScreenChip(string Label, string Value);

/// <summary>1 cot du bao gio. Label = "Screen.Now" cho gio dang dien ra, con lai "HH:00".</summary>
public sealed record ScreenHour(string Label, string? Temperature, string? Rain, int? WeatherCode, bool? IsDay);

/// <summary>
/// 1 hang du bao ngay. BarStart/BarEnd: vi tri thap/cao tren thanh khoang nhiet (0..1) so voi
/// min/max cua moi ngay dang hien; null khi thieu cao hoac thap.
/// </summary>
// IsToday: UI to dam hang hom nay ma khong so chuoi nhan "Hôm nay".
public sealed record ScreenDay(string Label, int? WeatherCode, string? Rain, string? Low, string? High, double? BarStart, double? BarEnd, bool IsToday = false);

public sealed record ScreenSun(string Sunrise, string Sunset, string DayLength);

public static class WeatherScreenModel
{
    // Cung so voi request chi tiet (1 cho duy nhat: WeatherService) - doi mot ben khong cat man hinh am tham.
    public const int MaxHours = WeatherService.DetailForecastHours;
    public const int MaxDays = WeatherService.DetailForecastDays;

    /// <param name="machineZone">Mui gio may (de ghi chu "giờ {dia diem}" khi lech); null = TimeZoneInfo.Local.</param>
    public static WeatherScreen Build(
        PlaceWeatherResult result, PlaceConfig place, DisplaySettings display, DateTimeOffset now, TimeSpan refreshInterval, TimeZoneInfo? machineZone = null)
    {
        result = result.WithoutExpired(now);
        var (language, units) = display;
        string Text(string key, params object[] args) => Strings.Get(language, key, args);
        string? error = result.ErrorText?.In(language) ?? result.Error;
        if (result.Weather is null || result.FetchedAt is null)
            return new WeatherScreen(place.DisplayName, ScreenStatus.NoData,
                // Van tach Mat mang / Loi du lieu (4xx), ke ca khi chua tung co du lieu.
                // 200 du lieu hong cung la "lỗi dữ liệu" (RefreshFailure.IsDataError, chung voi the).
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

        // KHOP DUNG NGAY (khong lay ngay gan nhat nhu DayFor): cache cu nhieu ngay khong duoc ghi so cua ngay khac
        // duoi nhan "hôm nay" -> thieu ngay hom nay thi cac muc theo ngay bi an.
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
            // Cung quy tac voi nhanh NoData (!IsDataError): Mat mang / Loi app = FromCache va khong phai loi du lieu.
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
            // Dang "12 km/h ĐB (giật 25)".
            string value = DisplayFormat.Wind(kmh, units.Wind, language);
            if (c.WindDirectionDegrees is { } deg) value += " " + DisplayFormat.Compass(deg, language);
            if (c.WindGustsKmh is { } gust) value = Text("Screen.Gust", value, DisplayFormat.Round(DisplayFormat.ConvertWind(gust, units.Wind)));
            Add("Screen.Wind", value);
        }
        if (c.PressureHpa is { } p) Add("Screen.Pressure", DisplayFormat.Pressure(p, units.Pressure, language));
        // Wireframe: "UV 6 (max 9)"; thieu chi so hien tai thi chi con "max 9".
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

    // Tu gio dang dien ra (moc gio + 1h > bay gio) toi da 24 cot. Cache cu -> it cot hon, khong bia.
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
        // Culture co dinh: "/" trong mau la dau gach, khong phai dau ngay cua tung vung.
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
