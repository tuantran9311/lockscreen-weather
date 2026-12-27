namespace LockscreenWeather.Core;

/// <summary>Mot dia diem can lay thoi tiet. Id on dinh dung lam khoa cache. TimeZone (IANA) cho nha khong tra mui gio.</summary>
public sealed record Place(string Id, double Latitude, double Longitude, string? TimeZone = null);

public enum Freshness
{
    /// <summary>Vua lay thanh cong trong lan lam moi nay.</summary>
    Fresh,
    /// <summary>Lan lam moi that bai; du lieu la ban cache cu (the hien nhan loi + "du lieu HH:mm").</summary>
    FromCache,
    /// <summary>Lan lam moi that bai va chua tung co cache.</summary>
    NoData,
    /// <summary>Doc tu cache khi chua lam moi (vd. luc provider vua khoi dong); "Cu" hay khong tinh theo tuoi du lieu.</summary>
    Stored,
}

/// <summary>Ly do lan lam moi that bai.</summary>
public enum RefreshFailure
{
    None,
    /// <summary>Loi mang, timeout, HTTP 5xx.</summary>
    Network,
    /// <summary>Nha cung cap tu choi request (HTTP 4xx, gom key sai va het han muc), hoac app tu chan vi cham tran.</summary>
    ApiRejected,
    /// <summary>HTTP 200 nhung response khong doc duoc hoac thieu truong bat buoc.</summary>
    InvalidResponse,
    /// <summary>Loi bat ngo cua chinh app (ngoai le noi bo), khong phai loi mang/du lieu.</summary>
    AppError,
    /// <summary>Nha dang chon can key ma nguoi dung chua nhap.</summary>
    MissingKey,
}

/// <summary>Nhom nhan trang thai cua 1 lan lam moi that bai (the + man hinh Thoi tiet dung chung).</summary>
public enum FailureClass
{
    /// <summary>"Mất mạng": mang / timeout / 5xx (va FromCache khong ro ly do).</summary>
    Offline,
    /// <summary>"Lỗi dữ liệu": 4xx, HTTP 200 du lieu hong - loi xac dinh, thu lai van loi.</summary>
    DataError,
    /// <summary>"Lỗi app": ngoai le noi bo cua app - co the thu lai.</summary>
    AppError,
}

public static class RefreshFailureExtensions
{
    /// <summary>
    /// Quy tac trang thai DUNG CHUNG cho the widget va man hinh Thoi tiet:
    /// 4xx va HTTP 200 du lieu hong -> "Lỗi dữ liệu"; loi bat ngo cua app -> "Lỗi app";
    /// con lai (mang/timeout/5xx) -> "Mất mạng".
    /// </summary>
    public static FailureClass Classify(this RefreshFailure failure) => failure switch
    {
        RefreshFailure.ApiRejected or RefreshFailure.InvalidResponse or RefreshFailure.MissingKey => FailureClass.DataError,
        RefreshFailure.AppError => FailureClass.AppError,
        _ => FailureClass.Offline,
    };

    /// <summary>Loi du lieu (4xx / 200 hong): bam Thu lai van loi ma ton 2,3 luot -> man hinh an nut Thu lai.</summary>
    public static bool IsDataError(this RefreshFailure failure) => failure.Classify() == FailureClass.DataError;
}

/// <summary>Ket qua lam moi cho 1 dia diem. Khong bao gio thieu phan tu: that bai van co ket qua (FromCache/NoData).</summary>
public sealed record PlaceWeatherResult(
    string PlaceId,
    Freshness Freshness,
    WeatherSnapshot? Weather,
    DateTimeOffset? FetchedAt,
    string? Error,
    RefreshFailure Failure = RefreshFailure.None,
    // Nha da cho du lieu nay (ghi cong theo day); null = Open-Meteo.
    string? Provider = null,
    // Ban dich duoc cua Error (Error la tieng Anh / nguyen van cua may chu, danh cho log); null = hien Error.
    LocalText? ErrorText = null)
{
    /// <summary>Qua thoi han giu du lieu theo dieu khoan cua nha do -> coi nhu khong co du lieu.</summary>
    public PlaceWeatherResult WithoutExpired(DateTimeOffset now) =>
        FetchedAt is { } at && ProviderCatalog.Get(Provider).MaxCacheAge is { } max && now - at > max
            ? this with { Freshness = Freshness.NoData, Weather = null, FetchedAt = null }
            : this;

    /// <summary>Du lieu cache hien co, chua qua lan lam moi nao (khong co cache -> NoData).</summary>
    public static PlaceWeatherResult FromStoredCache(string placeId, JsonFileWeatherCache cache)
    {
        var cached = cache.TryLoad(placeId);
        return cached is null
            ? new PlaceWeatherResult(placeId, Freshness.NoData, null, null, null)
            : new PlaceWeatherResult(placeId, Freshness.Stored, cached.Weather, cached.FetchedAt, null, Provider: cached.Provider);
    }
}

/// <summary>Du lieu thoi tiet cua 1 dia diem. Moi moc gio la DateTimeOffset theo mui gio cua dia diem.</summary>
public sealed record WeatherSnapshot(
    string TimeZoneId,
    int UtcOffsetSeconds,
    CurrentConditions Current,
    IReadOnlyList<DailyForecast> Days,
    IReadOnlyList<HourlyForecast> Hourly)
{
    /// <summary>Ngay (theo gio dia phuong cua dia diem) chua thoi diem quan trac hien tai; null neu khong xin du lieu ngay.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public DailyForecast? Today => DayFor(DateOnly.FromDateTime(Current.ObservedAt.DateTime));

    /// <summary>Ngay khop voi date (theo gio dia phuong); ngoai khoang du bao thi lay ngay gan nhat; khong co ngay nao -> null.</summary>
    public DailyForecast? DayFor(DateOnly date)
    {
        if (Days.Count == 0) return null;
        return Days.FirstOrDefault(d => d.Date == date) ?? (date > Days[^1].Date ? Days[^1] : Days[0]);
    }
}

/// <summary>
/// Nhiet do °C, gio km/h, ap suat hPa (don vi goc cua Open-Meteo; doi don vi o tang dinh dang).
/// Bat buoc: ObservedAt, Temperature, WeatherCode. Truong null = khong xin hoac API tra null/sai kieu.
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
    // them o CUOI, mac dinh null -> cho goi cu + cache cu van dung.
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
