namespace LockscreenWeather.Core;

/// <summary>Information about 1 provider: shown below the key box + call estimate + credit.</summary>
public sealed record ProviderInfo(
    string Id,
    string Name,
    bool NeedsKey,
    string ApiBase,
    int DailyDays,
    int HourlyHours,
    // Required credit, shown for the SOURCE OF THE DATA on screen.
    string Attribution,
    string AttributionUrl,
    string? KeyUrl = null,
    string? SignupUrl = null,
    int CallsPerCard = 1,
    // Limit of calls/day to compare the estimate with (0 = Open-Meteo, uses QuotaEstimate.SafeBudgetPerDay).
    int DailyLimit = 0,
    int? HourlyBudget = null,
    // The terms limit how long data may be kept; past that -> old values are not shown.
    TimeSpan? MaxCacheAge = null,
    // Has real data been fetched with 1 real account? If not -> it cannot be selected in the release version.
    bool Verified = false)
{
    public string About(UiLanguage language) => Strings.Get(language, $"Provider.{Id}.About");
    public string FreeLimits(UiLanguage language) => Strings.Get(language, $"Provider.{Id}.Limits");

    /// <summary>Warning / note right below the key box (none for providers without a key).</summary>
    public string? KeyNote(UiLanguage language) => NeedsKey ? Strings.Get(language, $"Provider.{Id}.Note") : null;

    /// <summary>Credit line that the provider requires word for word; WeatherAPI also requires a disclaimer.</summary>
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

    /// <summary>Hard limit set by this app for OpenWeather: more than 1,000 calls/day is charged.</summary>
    public const int OpenWeatherDailyCap = 900;

    private static readonly ProviderInfo Met = new(MetNorway, "MET Norway", false, "https://api.met.no/weatherapi/",
        9, 48,
        "Data from MET Norway (CC BY 4.0)", "https://api.met.no/", Verified: true);

    /// <summary>Providers the user can select (MET Norway is only the backup and not listed here).</summary>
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

    /// <summary>List for the Settings page. includeUnverified is on only in preview builds (PREVIEW_PROVIDERS).</summary>
    public static IReadOnlyList<ProviderInfo> Available(bool includeUnverified) =>
        Selectable.Where(p => p.Verified || includeUnverified).ToList();

    public static bool IsSelectable(string id) => Selectable.Any(p => p.Id == id);

    /// <summary>null (old cache, before there were several providers) = Open-Meteo.</summary>
    public static ProviderInfo Get(string? id) =>
        id == MetNorway ? Met : Selectable.FirstOrDefault(p => p.Id == (id ?? OpenMeteo)) ?? Selectable[0];

    /// <summary>Does this data belong to the selected provider (including its backup)? If not -> fetch again at once.</summary>
    public static bool Matches(string selected, string? dataProvider) =>
        (dataProvider ?? OpenMeteo) == selected || (selected == OpenMeteo && dataProvider == MetNorway);
}
