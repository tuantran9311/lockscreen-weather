using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LockscreenWeather.Core;

/// <summary>
/// 1 dia diem trong file cau hinh. Metrics = thong so bat, THEO THU TU UU TIEN nguoi dung xep:
/// muc phu dau tien trong danh sach duoc hien truoc tren the small.
/// </summary>
public sealed record PlaceConfig(
    string Id,
    string DisplayName,
    double Latitude,
    double Longitude,
    string? TimeZone,
    IReadOnlyList<Metric> Metrics,
    // null = theo app.
    TemperatureUnit? Unit = null,
    UiLanguage? Language = null,
    CardAppearance? Appearance = null)
{
    public Place ToPlace() => new(Id, Latitude, Longitude, TimeZone);

    /// <summary>Ngoai hinh the; null (file cu / chua chinh) = mac dinh = the hien tai.</summary>
    public CardAppearance EffectiveAppearance => Appearance ?? CardAppearance.Default;
}

/// <summary>Giao dien app (khong phai the).</summary>
public enum AppTheme { System, Light, Dark }

/// <summary>
/// Cau hinh app trong LocalState/config.json, dung chung giua provider va app quan ly (cung goi).
/// Schema v3. File khong co schemaVersion = v1. v1/v2 -> doi khi doc: don vi + ngon ngu (kem mac dinh cu °C, tieng Viet, km/h, hPa, km)
/// duoc ghi ro, nen the giu y nguyen.
/// Doc bang TryParse: cau hinh sai tra loi mo ta, khong nem.
/// </summary>
public sealed record AppConfig(
    int SchemaVersion,
    IReadOnlyList<PlaceConfig> Places,
    TimeSpan RefreshInterval,
    // Nha cung cap dang chon (ProviderCatalog). Key KHONG nam o day: xem ProviderKeyStore.
    string Provider = ProviderCatalog.OpenMeteo,
    // null = theo Windows.
    UiLanguage? Language = null,
    UnitSettings? Units = null,
    AppTheme Theme = AppTheme.System,
    // Ngoai hinh cho dia diem THEM MOI; null = mac dinh.
    CardAppearance? DefaultAppearance = null)
{
    public const int CurrentSchemaVersion = 3;
    public const int MaxDisplayNameLength = 20;

    /// <summary>Tap mac dinh: T, C, HL, PR, U (U = thoi diem cap nhat).</summary>
    public static readonly IReadOnlyList<Metric> DefaultMetrics =
        [Metric.Temperature, Metric.Condition, Metric.HighLow, Metric.PrecipitationChance, Metric.UpdatedAt];

    public static AppConfig Empty { get; } = new(CurrentSchemaVersion, [], TimeSpan.FromMinutes(30));

    /// <summary>Hop thong so cua moi dia diem: quyet dinh bien xin Open-Meteo (1 request gop moi dia diem).</summary>
    public IReadOnlyCollection<Metric> AllMetrics => Places.SelectMany(p => p.Metrics).ToHashSet();

    /// <summary>Lua chon cua dia diem -> cua app -> cua Windows (system). place null = the / man hinh khong thuoc dia diem nao.</summary>
    public DisplaySettings DisplayFor(PlaceConfig? place, DisplaySettings system)
    {
        var units = Units ?? system.Units;
        return new(place?.Language ?? Language ?? system.Language, place?.Unit is { } unit ? units with { Temperature = unit } : units);
    }

    /// <summary>
    /// Cai dat the cho 1 dia diem. Dong moc du lieu LUON co,
    /// ke ca khi file cau hinh khong bat U.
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

    // Nui thieu trong "appearance" giu mac dinh. Enum chi nhan ten (allowIntegerValues: false): gia tri la -> loi.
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

    // Unit, Language: chi v1 co o goc.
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

        // v1: khong co schemaVersion, unit/language toan cuc, bat buoc co it nhat 1 dia diem.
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
            // v1: gia tri toan cuc; v2: gia tri cua dia diem, thieu -> mac dinh cu; v3: thieu -> theo app.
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
    /// JSON schema v3 (app quan ly ghi; provider doc). "appearance" chi ghi khi khac mac dinh:
    /// file cua nguoi chua chinh ngoai hinh giu y nguyen nhu khi chua co num ngoai hinh (test golden).
    /// </summary>
    public string Serialize() => JsonSerializer.Serialize(new ConfigDto(
        CurrentSchemaVersion, (int)RefreshInterval.TotalMinutes,
        Language is { } l ? l.Info().Code : AutoLanguage, Units,
        Theme == AppTheme.System ? null : Theme,
        Provider == ProviderCatalog.OpenMeteo ? null : Provider,
        AppearanceDto.From(DefaultAppearance), Places.Select(PlaceDto.From)), WriteOptions);

    // Muc con o mac dinh thi khong ghi.
    private sealed record ConfigDto(
        int SchemaVersion,
        int RefreshMinutes,
        string UiLanguage,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] UnitSettings? Units,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AppTheme? Theme,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Provider,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AppearanceDto? DefaultAppearance,
        IEnumerable<PlaceDto> Places);

    // Dang ghi cua 1 dia diem. Thu tu thuoc tinh = thu tu trong file (golden). "unit", "language" (theo app) va "appearance" bi bo khi null;
    // cac truong khac (vd. timeZone: null) van ghi nhu truoc.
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

    /// <summary>Ghi nguyen tu: file tam roi doi ten (provider doc cung luc khong thay file do dang).</summary>
    public void SaveTo(string path)
    {
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, Serialize());
        File.Move(tmp, path, overwrite: true);
    }
}

public static class RefreshPolicy
{
    /// <summary>Can lay moi khi chua co du lieu hoac da qua tron 1 chu ky (giu quota: khong lay lai som).</summary>
    public static bool IsDue(DateTimeOffset? lastFetchedAt, DateTimeOffset now, TimeSpan interval) =>
        lastFetchedAt is null || now - lastFetchedAt.Value >= interval;

    /// <summary>Chu ky that: lay lai som 10 phut truoc khi du lieu het han giu, de the khong chop "chua co du lieu".</summary>
    public static TimeSpan IntervalFor(AppConfig config) =>
        ProviderCatalog.Get(config.Provider).MaxCacheAge is { } max && config.RefreshInterval > max - TimeSpan.FromMinutes(10)
            ? max - TimeSpan.FromMinutes(10) : config.RefreshInterval;
}

/// <summary>
/// Uoc tinh luot widget/ngay. Open-Meteo: request &gt; 10 bien tinh nhieu luot theo phan le (bien/10).
/// Tinh cach xau nhat: moi dia diem 1 request (tai lieu khong noi request gop toa do tinh the nao).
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
