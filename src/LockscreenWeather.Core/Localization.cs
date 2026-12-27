using System.Globalization;
using System.Resources;

[assembly: NeutralResourcesLanguage("en")]

namespace LockscreenWeather.Core;

// Ten Vietnamese / English co trong config v1, v2: giu nguyen.
public enum UiLanguage { Vietnamese, English, French, German, Russian, Japanese, Korean, ChineseSimplified, ChineseTraditional }

/// <summary>Code = BCP-47, ghi trong config.json va "lang" cua the. GeocodingCode: may chu geocoding chi hieu dung cac ma nay.</summary>
public sealed record LanguageInfo(UiLanguage Language, string Code, string NativeName, string CultureName, string GeocodingCode)
{
    public CultureInfo Culture { get; } = CultureInfo.GetCultureInfo(CultureName);
}

public static class Languages
{
    public static IReadOnlyList<LanguageInfo> All { get; } =
    [
        new(UiLanguage.English, "en", "English", "en-US", "en"),
        new(UiLanguage.Vietnamese, "vi", "Tiếng Việt", "vi-VN", "vi"),
        new(UiLanguage.French, "fr", "Français", "fr-FR", "fr"),
        new(UiLanguage.German, "de", "Deutsch", "de-DE", "de"),
        new(UiLanguage.Russian, "ru", "Русский", "ru-RU", "ru"),
        new(UiLanguage.Japanese, "ja", "日本語", "ja-JP", "ja"),
        new(UiLanguage.Korean, "ko", "한국어", "ko-KR", "ko"),
        // "zh-CN" tra ve tieng Anh; phai gui "zh".
        new(UiLanguage.ChineseSimplified, "zh-Hans", "简体中文", "zh-CN", "zh"),
        new(UiLanguage.ChineseTraditional, "zh-Hant", "繁體中文", "zh-TW", "zh-Hant"),
    ];

    public static LanguageInfo Info(this UiLanguage language) => All.First(l => l.Language == language);

    /// <summary>Ma BCP-47 hoac ten enum cu ("Vietnamese"); khong biet -> null.</summary>
    public static UiLanguage? Parse(string text) =>
        All.FirstOrDefault(l => l.Code.Equals(text, StringComparison.OrdinalIgnoreCase)
            || l.Language.ToString().Equals(text, StringComparison.OrdinalIgnoreCase))?.Language;

    /// <summary>Ngon ngu dau tien trong danh sach cua Windows ma app co; khong co cai nao -> tieng Anh.</summary>
    public static UiLanguage Match(IEnumerable<string> tags)
    {
        foreach (string tag in tags)
        {
            string[] parts = tag.Split('-');
            if (parts[0].Equals("zh", StringComparison.OrdinalIgnoreCase))
                return parts.Any(p => p.ToUpperInvariant() is "HANT" or "TW" or "HK" or "MO")
                    ? UiLanguage.ChineseTraditional : UiLanguage.ChineseSimplified;
            if (Parse(parts[0]) is { } known) return known;
        }
        return UiLanguage.English;
    }
}

/// <summary>Chuoi hien thi: Resources/Strings*.resx, tieng Anh la goc.</summary>
public static class Strings
{
    internal static ResourceManager Resources { get; } = new("LockscreenWeather.Core.Resources.Strings", typeof(Strings).Assembly);

    public static string Get(UiLanguage language, string key, params object[] args)
    {
        var culture = language.Info().Culture;
        string text = Resources.GetString(key, culture) ?? throw new MissingManifestResourceException($"No string '{key}'.");
        return args.Length == 0 ? text : string.Format(culture, text, args);
    }

    internal static string[] List(UiLanguage language, string key) => Get(language, key).Split('|');
}

/// <summary>Thong bao chua dich: noi hien thi chon ngon ngu. ToString = tieng Anh, danh cho log.</summary>
public sealed class LocalText(string key, params object[] args)
{
    public string In(UiLanguage language) => Strings.Get(language, key, args);
    public override string ToString() => In(UiLanguage.English);
}
