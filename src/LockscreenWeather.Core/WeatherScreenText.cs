namespace LockscreenWeather.Core;

/// <summary>
/// Chuoi phu cua man hinh Thoi tiet: ghep tu WeatherScreen de UI chi gan chuoi,
/// moi chuoi co test. Khong bia so: gia tri thieu -> "" hoac "—".
/// </summary>
public static class WeatherScreenText
{
    public const string Missing = "—";

    public static string Loading(UiLanguage language) => Strings.Get(language, "Screen.Loading");

    public static string ManualRefreshLocked(UiLanguage language) =>
        Strings.Get(language, "Screen.Locked", (int)DetailFetchPolicy.ManualRefreshLock.TotalSeconds);

    /// <summary>"Cập nhật HH:mm" (+ " (giờ X)" khi lech mui gio may); chua co du lieu -> "Đang tải…" khi dang lay, con lai "".</summary>
    public static string UpdatedLine(WeatherScreen s, bool loading) =>
        s.UpdatedText is null ? (loading ? Loading(s.Language) : "") : s.UpdatedText + (s.ZoneNote is null ? "" : $" ({s.ZoneNote})");

    /// <summary>Khung "chua tung co du lieu": dang lay -> "Đang tải…", con lai nhan trang thai (tach mat mang / loi du lieu).</summary>
    public static string NoDataLine(WeatherScreen s, bool loading) => loading ? Loading(s.Language) : s.StatusText ?? Strings.Get(s.Language, "Screen.NoData");

    public static string Rain(string? percent) => percent is null ? "" : "💧" + percent;

    public static string OrDash(string? value) => value ?? Missing;

    public static string SunLine(UiLanguage language, ScreenSun sun) =>
        Strings.Get(language, "Screen.SunLine", sun.Sunrise, sun.Sunset, sun.DayLength);

    /// <summary>"Theo giờ — 24 giờ tới"; nguon it gio hon -> so gio that.</summary>
    public static string HoursHeader(UiLanguage language, int count) =>
        Strings.Get(language, "Screen.Hours", count is > 0 and < WeatherScreenModel.MaxHours ? count : WeatherScreenModel.MaxHours);

    /// <summary>"10 ngày tới"; cache it ngay hon (vd. cache widget 2 ngay) -> "N ngày tới" (khong hua 10 ngay).</summary>
    public static string DaysHeader(UiLanguage language, int count) =>
        Strings.Get(language, "Screen.Days", count is > 0 and < WeatherScreenModel.MaxDays ? count : WeatherScreenModel.MaxDays);
}
