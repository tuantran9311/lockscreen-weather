using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LockscreenWeather.Core;

/// <summary>
/// 1 place in the config file. Metrics = metrics that are on, IN THE PRIORITY ORDER set by the user:
/// the first detail in the list is shown first on the small card.
/// </summary>
public sealed record PlaceConfig(
    string Id,
    string DisplayName,
    double Latitude,
    double Longitude,
    string? TimeZone,
    IReadOnlyList<Metric> Metrics,
    // null = same as the app.
    TemperatureUnit? Unit = null,
    UiLanguage? Language = null,
    CardAppearance? Appearance = null)
{
    public Place ToPlace() => new(Id, Latitude, Longitude, TimeZone);

    /// <summary>Card appearance; null (old file / never changed) = default = the current card.</summary>
    public CardAppearance EffectiveAppearance => Appearance ?? CardAppearance.Default;
}

/// <summary>Theme of the app (not of the card).</summary>
public enum AppTheme { System, Light, Dark }

/// <summary>
/// App config in LocalState/config.json, shared by the provider and the management app (same package).
/// Schema v3. A file without schemaVersion = v1. v1/v2 -> converted on read: units + language (with the old defaults °C, Vietnamese, km/h, hPa, km)
/// are written out explicitly, so the card stays exactly the same.
/// Read with TryParse: a wrong config returns a descriptive error, it does not throw.
/// </summary>
public sealed record AppConfig(
    int SchemaVersion,
    IReadOnlyList<PlaceConfig> Places,
    TimeSpan RefreshInterval,
    // Selected provider (ProviderCatalog). The key is NOT here: see ProviderKeyStore.
    string Provider = ProviderCatalog.OpenMeteo,
    // null = same as Windows.
    UiLanguage? Language = null,
    UnitSettings? Units = null,
    AppTheme Theme = AppTheme.System,
    // Appearance for NEWLY ADDED places; null = default.
    CardAppearance? DefaultAppearance = null)
{
    public const int CurrentSchemaVersion = 3;
    public const int MaxDisplayNameLength = 20;

    /// <summary>Default set: T, C, HL, PR, U (U = time of the update).</summary>
    public static readonly IReadOnlyList<Metric> DefaultMetrics =
        [Metric.Temperature, Metric.Condition, Metric.HighLow, Metric.PrecipitationChance, Metric.UpdatedAt];

    public static AppConfig Empty { get; } = new(CurrentSchemaVersion, [], TimeSpan.FromMinutes(30));

    /// <summary>Union of the metrics of all places: decides which variables are requested from Open-Meteo (1 request for all places).</summary>
    public IReadOnlyCollection<Metric> AllMetrics => Places.SelectMany(p => p.Metrics).ToHashSet();

    /// <summary>Choice of the place -> of the app -> of Windows (system). place null = a card / screen that belongs to no place.</summary>
    public DisplaySettings DisplayFor(PlaceConfig? place, DisplaySettings system)
    {
        var units = Units ?? system.Units;
        return new(place?.Language ?? Language ?? system.Language, place?.Unit is { } unit ? units with { Temperature = unit } : units);
    }

    /// <summary>
    /// Card settings for 1 place. The data time line is ALWAYS there,
    /// even if the config file does not turn on U.
    /// </summary>
    public CardSettings CardSettingsFor(PlaceConfig place, DisplaySettings system)
    {
        var (language, units) = DisplayFor(place, system);
        return new(place.DisplayName, units.Temperature, language,
            place.Metrics.Contains(Metric.UpdatedAt) ? place.Metrics : [.. place.Metrics, Metric.UpdatedAt], units.Wind, units.Pressure);
    }

    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    private sealed record RawPlace(string? Id, string? DisplayName, double? Latitude, double? Longitude, string? TimeZone,
        List<Metric>? Metrics, TemperatureUnit? Unit, string? Language, RawAppearance? Appearance);

    // Knobs missing in "appearance" keep the default. Enums accept names only (allowIntegerValues: false): unknown value -> error.
    private sealed record RawAppearance(CardColor? Color, CardTextSize? Size, bool? Bold)
    {
        public CardAppearance ToAppearance() => new(
            Color ?? CardAppearance.Default.Color, Size ?? CardAppearance.Default.Size, Bold ?? CardAppearance.Default.Bold);
    }

    private sealed record RawUnits(TemperatureUnit? Temperature, WindUnit? Wind, PressureUnit? Pressure, DistanceUnit? Distance)
    {
        public UnitSettings ToUnits() => new(Temperature ?? UnitSettings.Metric.Temperature, Wind ?? UnitSettings.Metric.Wind,
            Pressure ?? UnitSettings.Metric.Pressure, Distance ?? UnitSettings.Metric.Distance);
    }

    // Unit, Language: only v1 has them at the root.
    private sealed record RawConfig(int? SchemaVersion, List<RawPlace>? Places, TemperatureUnit? Unit, string? Language, int? RefreshMinutes, string? Provider,
        string? UiLanguage, RawUnits? Units, AppTheme? Theme, RawAppearance? DefaultAppearance);

    private const string AutoLanguage = "auto";

    public static (AppConfig? Config, LocalText? Error) TryParse(string json)
    {
        static (AppConfig?, LocalText?) Bad(string key, params object[] args) => (null, new LocalText("Config." + key, args));

        RawConfig? raw;
        try
        {
            raw = JsonSerializer.Deserialize<RawConfig>(json, ReadOptions);
        }
        catch (JsonException ex)
        {
            return Bad("Unreadable", ex.Message);
        }
        if (raw is null) return Bad("Empty");

        // v1: no schemaVersion, global unit/language, at least 1 place required.
        int version = raw.SchemaVersion ?? 1;
        if (version is < 1 or > CurrentSchemaVersion)
            return Bad("Schema", version, CurrentSchemaVersion);
        var rawPlaces = raw.Places ?? [];
        if (version == 1 && rawPlaces.Count == 0)
            return Bad("NoPlace");
        if (rawPlaces.Count > WeatherService.MaxPlaces)
            return Bad("TooMany", WeatherService.MaxPlaces, rawPlaces.Count);

        int minutes = raw.RefreshMinutes ?? 30;
        if (minutes is < 30 or > 60)
            return Bad("Interval", minutes);

        string provider = raw.Provider ?? ProviderCatalog.OpenMeteo;
        if (!ProviderCatalog.IsSelectable(provider)) return Bad("Provider", provider);

        UiLanguage? appLanguage = null;
        if (raw.UiLanguage is { } code && !code.Equals(AutoLanguage, StringComparison.OrdinalIgnoreCase)
            && (appLanguage = Languages.Parse(code)) is null) return Bad("Language", code);

        var places = new List<PlaceConfig>();
        foreach (var p in rawPlaces)
        {
            if (string.IsNullOrWhiteSpace(p.Id)) return Bad("MissingId");
            if (places.Any(x => x.Id == p.Id)) return Bad("DuplicateId", p.Id);
            if (string.IsNullOrWhiteSpace(p.DisplayName) || p.DisplayName.Length > MaxDisplayNameLength)
                return Bad("BadName", p.Id, MaxDisplayNameLength);
            if (p.Latitude is not { } lat || lat is < -90 or > 90) return Bad("BadLatitude", p.Id);
            if (p.Longitude is not { } lon || lon is < -180 or > 180) return Bad("BadLongitude", p.Id);
            // v1: global value; v2: value of the place, missing -> old default; v3: missing -> same as the app.
            string? languageText = version == 1 ? raw.Language : p.Language;
            UiLanguage? language = languageText is null ? null : Languages.Parse(languageText);
            if (languageText is not null && language is null) return Bad("Language", languageText);
            var unit = version == 1 ? raw.Unit : p.Unit;
            if (version < 3)
            {
                language ??= Core.UiLanguage.Vietnamese;
                unit ??= TemperatureUnit.Celsius;
            }
            places.Add(new PlaceConfig(p.Id, p.DisplayName, lat, lon, p.TimeZone,
                p.Metrics is null ? DefaultMetrics : p.Metrics.Distinct().ToList(),
                unit, language,
                p.Appearance?.ToAppearance()));
        }

        return (new AppConfig(CurrentSchemaVersion, places, TimeSpan.FromMinutes(minutes), provider, appLanguage,
            raw.Units?.ToUnits() ?? (version < 3 ? UnitSettings.Metric : null),
            raw.Theme ?? AppTheme.System, raw.DefaultAppearance?.ToAppearance()), null);
    }

    /// <summary>
    /// JSON schema v3 (written by the management app; read by the provider). "appearance" is written only when it differs from the default:
    /// the file of someone who never changed the appearance stays exactly as it was before the appearance knobs existed (golden test).
    /// </summary>
    public string Serialize() => JsonSerializer.Serialize(new ConfigDto(
        CurrentSchemaVersion, (int)RefreshInterval.TotalMinutes,
        Language is { } l ? l.Info().Code : AutoLanguage, Units,
        Theme == AppTheme.System ? null : Theme,
        Provider == ProviderCatalog.OpenMeteo ? null : Provider,
        AppearanceDto.From(DefaultAppearance), Places.Select(PlaceDto.From)), WriteOptions);

    // An item at its default is not written.
    private sealed record ConfigDto(
        int SchemaVersion,
        int RefreshMinutes,
        string UiLanguage,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] UnitSettings? Units,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AppTheme? Theme,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Provider,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AppearanceDto? DefaultAppearance,
        IEnumerable<PlaceDto> Places);

    // Written form of 1 place. Property order = order in the file (golden). "unit", "language" (same as the app) and "appearance" are left out when null;
    // other fields (e.g. timeZone: null) are still written as before.
    private sealed record PlaceDto(
        string Id,
        string DisplayName,
        double Latitude,
        double Longitude,
        string? TimeZone,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TemperatureUnit? Unit,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Language,
        IReadOnlyList<Metric> Metrics,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AppearanceDto? Appearance)
    {
        public static PlaceDto From(PlaceConfig p) => new(
            p.Id, p.DisplayName, p.Latitude, p.Longitude, p.TimeZone, p.Unit, p.Language?.Info().Code, p.Metrics,
            AppearanceDto.From(p.Appearance));
    }

    private sealed record AppearanceDto(CardColor Color, CardTextSize Size, bool Bold)
    {
        public static AppearanceDto? From(CardAppearance? a) => a is null || a == CardAppearance.Default ? null : new(a.Color, a.Size, a.Bold);
    }

    /// <summary>Atomic write: temporary file, then rename (a provider reading at the same time never sees a half-written file).</summary>
    public void SaveTo(string path)
    {
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, Serialize());
        File.Move(tmp, path, overwrite: true);
    }
}

public static class RefreshPolicy
{
    /// <summary>A fetch is due when there is no data yet or a full interval has passed (saves quota: no early fetch).</summary>
    public static bool IsDue(DateTimeOffset? lastFetchedAt, DateTimeOffset now, TimeSpan interval) =>
        lastFetchedAt is null || now - lastFetchedAt.Value >= interval;

    /// <summary>Effective interval: refresh 10 minutes before the data reaches its retention limit, so that the card does not flash "no data yet".</summary>
    public static TimeSpan IntervalFor(AppConfig config) =>
        ProviderCatalog.Get(config.Provider).MaxCacheAge is { } max && config.RefreshInterval > max - TimeSpan.FromMinutes(10)
            ? max - TimeSpan.FromMinutes(10) : config.RefreshInterval;
}

/// <summary>
/// Estimate of widget calls per day. Open-Meteo: a request with &gt; 10 variables counts as several calls, fractionally (variables/10).
/// Worst case is assumed: 1 request per place (the documentation does not say how a request with several coordinates is counted).
/// </summary>
public sealed record QuotaEstimate(int Variables, double CallsPerRequest, int CallsPerDay, int BudgetPerDay = QuotaEstimate.SafeBudgetPerDay, bool AboveHourlyBudget = false)
{
    public const int SafeBudgetPerDay = 240;

    public bool AboveSafeBudget => CallsPerDay > BudgetPerDay || AboveHourlyBudget;

    public static QuotaEstimate For(AppConfig config)
    {
        var info = ProviderCatalog.Get(config.Provider);
        if (info.Id != ProviderCatalog.OpenMeteo)
        {
            double perHour = config.Places.Count * info.CallsPerCard * (TimeSpan.FromHours(1) / config.RefreshInterval);
            return new QuotaEstimate(0, info.CallsPerCard, (int)Math.Round(perHour * 24, MidpointRounding.AwayFromZero),
                info.DailyLimit, info.HourlyBudget is { } h && perHour > h);
        }
        int variables = OpenMeteoVariables.For(config.AllMetrics).Count;
        double perRequest = Math.Max(1.0, variables / 10.0);
        double refreshesPerDay = TimeSpan.FromDays(1) / config.RefreshInterval;
        int perDay = (int)Math.Round(config.Places.Count * refreshesPerDay * perRequest, MidpointRounding.AwayFromZero);
        return new QuotaEstimate(variables, perRequest, perDay);
    }
}
