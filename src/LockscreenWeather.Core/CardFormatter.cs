namespace LockscreenWeather.Core;

/// <summary>Cac thong so nguoi dung bat/tat cho tung dia diem.</summary>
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
    /// <summary>Lam moi that bai vi mang / timeout / 5xx: "Mat mang · du lieu HH:mm".</summary>
    Offline,
    /// <summary>4xx hoac HTTP 200 du lieu hong: "Loi du lieu · du lieu HH:mm".</summary>
    DataError,
    NoData,
    /// <summary>Loi bat ngo cua app: "Loi app · du lieu HH:mm".</summary>
    AppError,
}

/// <summary>
/// Noi dung the small. Khong co truong dong ho / ngay thang:
/// moc gio duy nhat la FreshnessText ("Cap nhat HH:mm" / "Cu · HH:mm").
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
    /// So muc toi da tren the small. Do tren lock screen that: duoi hang nhiet do chi vua
    /// 2 dong phu -> 1 dong muc + 1 dong moc du lieu.
    /// </summary>
    public const int MaxSmallDetails = 2;

    // Cac thong so la MUC PHU (dong o cot phai). Thu tu uu tien = thu tu trong EnabledMetrics.
    // T, C, U khong phai muc phu: nhiet do / trang thai / moc du lieu co cho rieng.
    private static readonly HashSet<Metric> DetailMetrics =
    [
        Metric.FeelsLike, Metric.HighLow, Metric.Humidity, Metric.Wind, Metric.Pressure,
        Metric.UvIndex, Metric.PrecipitationChance, Metric.SunriseSunset,
        Metric.HourlyForecast, Metric.DailyForecast,
    ];

    // Du bao gio / ngay khong vua size small: luon bi luoc tren the small.
    private static readonly HashSet<Metric> NotOnSmall = [Metric.HourlyForecast, Metric.DailyForecast];

    /// <summary>
    /// Ke hoach hien thi muc phu cho app quan ly (khong can du lieu): theo thu tu uu tien,
    /// MaxSmallDetails muc dau duoc hien, cac muc sau "khong du cho tren the small, se khong hien".
    /// (Muc thieu du lieu luc hien thi se nhuong cho muc ke tiep - xem Format.)
    /// </summary>
    public static (IReadOnlyList<Metric> Shown, IReadOnlyList<Metric> NotFitting) PlanDetails(IEnumerable<Metric> metrics)
    {
        var details = metrics.Where(DetailMetrics.Contains).Distinct().ToList();
        var fitting = details.Where(m => !NotOnSmall.Contains(m)).Take(MaxSmallDetails).ToList();
        return (fitting, details.Where(m => !fitting.Contains(m)).ToList());
    }

    /// <summary>The cho o (instance) chua duoc gan dia diem nao - khong de trong.</summary>
    public static SmallCard NoPlaceForSlot(UiLanguage language) =>
        new("", null, null, null, [], Strings.Get(language, "Card.NoPlace"), CardState.NoData, 0, null);

    /// <summary>
    /// now: thoi diem hien thi; refreshInterval: chu ky lam moi da chot.
    /// Du lieu gia hon 2 x chu ky -> "Cu". Lan lam moi that bai -> "Mat mang",
    /// rieng 4xx va HTTP 200 du lieu hong -> "Loi du lieu" (RefreshFailure.IsDataError, chung voi man hinh Thoi tiet).
    /// Khong bao gio tra the trong: chua co du lieu -> thong bao thiet lap.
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

        // Cao/thap va mat troi theo NGAY HIEN THI tai dia diem, khong theo ngay quan trac (cache qua dem).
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
        // Truong thieu (null) bi bo rieng tung muc va khong tinh la "bi luoc vi thieu cho".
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

    /// <summary>Chuoi cua 1 muc; null neu du lieu muc do thieu (bo rieng muc, khong lam hong the).</summary>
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
            // Kha nang mua = max cua ngay dang hien thi; nhan rut gon "Mua x%".
            Metric.PrecipitationChance when day?.PrecipitationProbabilityMax is { } rain => Text("Card.Rain", rain),
            Metric.SunriseSunset when day is { Sunrise: { } rise, Sunset: { } set } => Text("Card.Sun", Clock(rise), Clock(set)),
            _ => null,
        };
    }

    // Dung chung voi man hinh Thoi tiet: xem DisplayFormat.
    private static string Degrees(double celsius, TemperatureUnit unit) => DisplayFormat.Degrees(celsius, unit);

    private static string Clock(DateTimeOffset local) => DisplayFormat.Clock(local);
}
