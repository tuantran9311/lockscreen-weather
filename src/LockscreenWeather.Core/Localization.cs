using System.Globalization;
using System.Resources;

[assembly: NeutralResourcesLanguage("en")]

namespace LockscreenWeather.Core;

// The names Vietnamese / English are in v1 and v2 configs: keep them.
public enum UiLanguage { Vietnamese, English, French, German, Russian, Japanese, Korean, ChineseSimplified, ChineseTraditional }

/// <summary>Code = BCP-47, written to config.json and to "lang" of the card. GeocodingCode: the geocoding server understands only these codes.</summary>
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
        // "zh-CN" returns English; "zh" must be sent.
        new(UiLanguage.ChineseSimplified, "zh-Hans", "简体中文", "zh-CN", "zh"),
        new(UiLanguage.ChineseTraditional, "zh-Hant", "繁體中文", "zh-TW", "zh-Hant"),
    ];

    public static LanguageInfo Info(this UiLanguage language) => All.First(l => l.Language == language);

    /// <summary>BCP-47 code or old enum name ("Vietnamese"); unknown -> null.</summary>
    public static UiLanguage? Parse(string text) =>
        All.FirstOrDefault(l => l.Code.Equals(text, StringComparison.OrdinalIgnoreCase)
            || l.Language.ToString().Equals(text, StringComparison.OrdinalIgnoreCase))?.Language;

    /// <summary>First language in the Windows list that the app has; none -> English.</summary>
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

/// <summary>Display texts: Resources/Strings*.resx, English is the original.</summary>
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

/// <summary>Message not translated yet: the place that shows it chooses the language. ToString = English, for the log.</summary>
public sealed class LocalText(string key, params object[] args)
{
    public string In(UiLanguage language) => Strings.Get(language, key, args);
    public override string ToString() => In(UiLanguage.English);
}
