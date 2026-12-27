namespace LockscreenWeather.Core;

/// <summary>
/// WMO weather code -> display text (texts "Code.*"). Open-Meteo uses it directly; other providers are converted to it (ConditionCodes).
/// Codes 4-19, 38, 68, 69, 79 (WMO 4677) come only from other providers.
/// English: verbatim from the table at https://open-meteo.com/en/docs (without the (*) of 96/99). Other languages: translations of this project.
/// </summary>
public static class WeatherCodes
{
    public static string Describe(int code, UiLanguage language) =>
        Strings.Get(language, Strings.Resources.GetString($"Code.{code}") is null ? "Code.Unknown" : $"Code.{code}");

    /// <summary>For the lock screen card: full names that do not fit on 1 line have a short version "CodeShort.*".</summary>
    public static string DescribeShort(int code, UiLanguage language) =>
        Strings.Resources.GetString($"CodeShort.{code}") is null ? Describe(code, language) : Strings.Get(language, $"CodeShort.{code}");
}
