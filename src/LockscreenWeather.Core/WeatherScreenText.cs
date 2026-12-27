namespace LockscreenWeather.Core;

/// <summary>
/// Secondary texts of the Weather screen: composed from WeatherScreen, so that the UI only assigns texts
/// and every text has a test. No made-up numbers: missing value -> "" or "—".
/// </summary>
public static class WeatherScreenText
{
    public const string Missing = "—";

    public static string Loading(UiLanguage language) => Strings.Get(language, "Screen.Loading");

    public static string ManualRefreshLocked(UiLanguage language) =>
        Strings.Get(language, "Screen.Locked", (int)DetailFetchPolicy.ManualRefreshLock.TotalSeconds);

    /// <summary>"Updated HH:mm" (+ " (X time)" when it differs from the time zone of the PC); no data yet -> "Loading…" while fetching, otherwise "".</summary>
    public static string UpdatedLine(WeatherScreen s, bool loading) =>
        s.UpdatedText is null ? (loading ? Loading(s.Language) : "") : s.UpdatedText + (s.ZoneNote is null ? "" : $" ({s.ZoneNote})");

    /// <summary>The "never had any data" block: fetching -> "Loading…", otherwise the status label (offline and data error are separate).</summary>
    public static string NoDataLine(WeatherScreen s, bool loading) => loading ? Loading(s.Language) : s.StatusText ?? Strings.Get(s.Language, "Screen.NoData");

    public static string Rain(string? percent) => percent is null ? "" : "💧" + percent;

    public static string OrDash(string? value) => value ?? Missing;

    public static string SunLine(UiLanguage language, ScreenSun sun) =>
        Strings.Get(language, "Screen.SunLine", sun.Sunrise, sun.Sunset, sun.DayLength);

    /// <summary>"Hourly — next 24 hours"; source has fewer hours -> the real number of hours.</summary>
    public static string HoursHeader(UiLanguage language, int count) =>
        Strings.Get(language, "Screen.Hours", count is > 0 and < WeatherScreenModel.MaxHours ? count : WeatherScreenModel.MaxHours);

    /// <summary>"Next days: 10"; cache has fewer days (e.g. widget cache 2 days) -> "Next days: N" (10 days are not promised).</summary>
    public static string DaysHeader(UiLanguage language, int count) =>
        Strings.Get(language, "Screen.Days", count is > 0 and < WeatherScreenModel.MaxDays ? count : WeatherScreenModel.MaxDays);
}
