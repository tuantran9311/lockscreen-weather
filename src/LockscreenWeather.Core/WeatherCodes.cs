namespace LockscreenWeather.Core;

/// <summary>
/// Ma thoi tiet WMO -> mo ta hien thi (chuoi "Code.*"). Open-Meteo dung truc tiep; nha khac quy ve day (ConditionCodes).
/// Ma 4-19, 38, 68, 69, 79 (WMO 4677) chi den tu nha khac.
/// Tieng Anh: nguyen van bang trong https://open-meteo.com/en/docs (bo dau (*) cua 96/99). Ngon ngu khac: ban dich cua du an.
/// </summary>
public static class WeatherCodes
{
    public static string Describe(int code, UiLanguage language) =>
        Strings.Get(language, Strings.Resources.GetString($"Code.{code}") is null ? "Code.Unknown" : $"Code.{code}");

    /// <summary>Cho the tren lock screen: ten day du nao khong vua 1 dong thi co ban rut gon "CodeShort.*".</summary>
    public static string DescribeShort(int code, UiLanguage language) =>
        Strings.Resources.GetString($"CodeShort.{code}") is null ? Describe(code, language) : Strings.Get(language, $"CodeShort.{code}");
}
