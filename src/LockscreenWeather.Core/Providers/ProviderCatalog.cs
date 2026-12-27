namespace LockscreenWeather.Core;

/// <summary>Thong tin 1 nha cung cap: hien duoi o nhap key + uoc tinh luot + ghi cong.</summary>
public sealed record ProviderInfo(
    string Id,
    string Name,
    bool NeedsKey,
    string ApiBase,
    int DailyDays,
    int HourlyHours,
    // Ghi cong bat buoc, hien theo NGUON CUA DU LIEU dang hien.
    string Attribution,
    string AttributionUrl,
    string? KeyUrl = null,
    string? SignupUrl = null,
    int CallsPerCard = 1,
    // Han muc luot/ngay de so voi uoc tinh (0 = Open-Meteo, dung QuotaEstimate.SafeBudgetPerDay).
    int DailyLimit = 0,
    int? HourlyBudget = null,
    // Dieu khoan gioi han thoi gian giu du lieu; qua han -> khong hien so cu.
    TimeSpan? MaxCacheAge = null,
    // Da lay du lieu that bang 1 tai khoan that chua? Chua -> khong cho chon trong ban phat hanh.
    bool Verified = false)
{
    public string About(UiLanguage language) => Strings.Get(language, $"Provider.{Id}.About");
    public string FreeLimits(UiLanguage language) => Strings.Get(language, $"Provider.{Id}.Limits");

    /// <summary>Canh bao / luu y ngay duoi o key (nha khong can key thi khong co).</summary>
    public string? KeyNote(UiLanguage language) => NeedsKey ? Strings.Get(language, $"Provider.{Id}.Note") : null;

    /// <summary>Cau ghi cong nha do bat buoc giu nguyen van; WeatherAPI doi them loi mien tru.</summary>
    public string Credit(UiLanguage language) =>
        Id == ProviderCatalog.WeatherApi ? $"{Attribution} · {Strings.Get(language, "Provider.weatherapi.Disclaimer")}" : Attribution;
}

public static class ProviderCatalog
{
    /// <summary>Required credit for place search (GeoNames data, through Open-Meteo). Not translated, like the other credits.</summary>
    public const string PlaceNamesCredit = "Place names by GeoNames (CC BY 4.0)";

    public const string OpenMeteo = "open-meteo";
    public const string MetNorway = "met-norway";
    public const string WeatherApi = "weatherapi";
    public const string OpenWeather = "openweather";
    public const string VisualCrossing = "visual-crossing";
    public const string Tomorrow = "tomorrow-io";
    public const string PirateWeather = "pirate-weather";

    /// <summary>Tran cung tu dat cho OpenWeather: qua 1.000 luot/ngay la bi tinh tien.</summary>
    public const int OpenWeatherDailyCap = 900;

    private static readonly ProviderInfo Met = new(MetNorway, "MET Norway", false, "https://api.met.no/weatherapi/",
        9, 48,
        "Data from MET Norway (CC BY 4.0)", "https://api.met.no/", Verified: true);

    /// <summary>Cac nha nguoi dung chon duoc (MET Norway chi la du phong, khong co o day).</summary>
    public static IReadOnlyList<ProviderInfo> Selectable { get; } =
    [
        new(OpenMeteo, "Open-Meteo", false, "https://api.open-meteo.com/v1/",
            10, 24,
            "Weather data by Open-Meteo.com (CC BY 4.0)", "https://open-meteo.com/", Verified: true),
        new(WeatherApi, "WeatherAPI.com", true, "https://api.weatherapi.com/v1/",
            3, 72,
            "Powered by WeatherAPI.com", "https://www.weatherapi.com/",
            "https://www.weatherapi.com/my/", "https://www.weatherapi.com/signup.aspx",
            DailyLimit: 100_000 / 31, MaxCacheAge: TimeSpan.FromMinutes(60)),
        new(OpenWeather, "OpenWeather One Call", true, "https://api.openweathermap.org/data/4.0/onecall/",
            8, 20,
            "Weather data provided by OpenWeather", "https://openweathermap.org/",
            "https://home.openweathermap.org/api_keys", "https://home.openweathermap.org/users/sign_up",
            CallsPerCard: 2, DailyLimit: OpenWeatherDailyCap),
        new(VisualCrossing, "Visual Crossing", true, "https://weather.visualcrossing.com/VisualCrossingWebServices/rest/services/timeline/",
            15, 48,
            "Weather data provided by Visual Crossing Weather", "https://www.visualcrossing.com/",
            "https://www.visualcrossing.com/account", "https://www.visualcrossing.com/sign-up",
            DailyLimit: 1000),
        new(Tomorrow, "Tomorrow.io", true, "https://api.tomorrow.io/v4/weather/",
            5, 120,
            "Powered by Tomorrow.io", "https://www.tomorrow.io/",
            "https://app.tomorrow.io/development/keys", "https://app.tomorrow.io/signup",
            CallsPerCard: 2, DailyLimit: 500, HourlyBudget: 15),
        new(PirateWeather, "Pirate Weather", true, "https://api.pirateweather.net/forecast/",
            8, 48,
            "Powered by Pirate Weather", "https://pirateweather.net/",
            "https://pirate-weather.apiable.io/products/weatherdata/plans", "https://pirate-weather.apiable.io/",
            DailyLimit: 10_000 / 31),
    ];

    /// <summary>Danh sach cho trang Cai dat. includeUnverified chi bat o ban thu (PREVIEW_PROVIDERS).</summary>
    public static IReadOnlyList<ProviderInfo> Available(bool includeUnverified) =>
        Selectable.Where(p => p.Verified || includeUnverified).ToList();

    public static bool IsSelectable(string id) => Selectable.Any(p => p.Id == id);

    /// <summary>null (cache cu, truoc khi co nhieu nha) = Open-Meteo.</summary>
    public static ProviderInfo Get(string? id) =>
        id == MetNorway ? Met : Selectable.FirstOrDefault(p => p.Id == (id ?? OpenMeteo)) ?? Selectable[0];

    /// <summary>Du lieu nay co dung la cua nha dang chon (gom du phong cua no) khong? Khong -> can lay lai ngay.</summary>
    public static bool Matches(string selected, string? dataProvider) =>
        (dataProvider ?? OpenMeteo) == selected || (selected == OpenMeteo && dataProvider == MetNorway);
}
