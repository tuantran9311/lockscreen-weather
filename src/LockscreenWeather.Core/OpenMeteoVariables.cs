namespace LockscreenWeather.Core;

/// <summary>Cac bien Open-Meteo can xin, chia theo khoi.</summary>
public sealed record OpenMeteoVariableSet(
    IReadOnlyList<string> Current,
    IReadOnlyList<string> Daily,
    IReadOnlyList<string> Hourly)
{
    /// <summary>Tong so bien. Open-Meteo tinh request &gt; 10 bien la nhieu luot (theo phan le).</summary>
    public int Count => Current.Count + Daily.Count + Hourly.Count;
}

/// <summary>
/// Danh sach bien dung theo tap thong so dang bat.
/// Luon xin cac bien bat buoc (nhiet do, ma thoi tiet) + is_day de chon icon ngay/dem.
/// </summary>
public static class OpenMeteoVariables
{
    private static readonly string[] AlwaysCurrent = ["temperature_2m", "weather_code", "is_day"];

    // Thu tu = thu tu enum Metric, de URL on dinh.
    private static readonly Dictionary<Metric, (string[] Current, string[] Daily, string[] Hourly)> PerMetric = new()
    {
        [Metric.FeelsLike] = (["apparent_temperature"], [], []),
        [Metric.HighLow] = ([], ["temperature_2m_max", "temperature_2m_min"], []),
        [Metric.Humidity] = (["relative_humidity_2m"], [], []),
        [Metric.Wind] = (["wind_speed_10m", "wind_direction_10m"], [], []),
        [Metric.Pressure] = (["pressure_msl"], [], []),
        [Metric.UvIndex] = (["uv_index"], [], []),
        // Quyet dinh 22/12: kha nang mua = max cua ngay dang hien thi.
        [Metric.PrecipitationChance] = ([], ["precipitation_probability_max"], []),
        [Metric.HourlyForecast] = ([], [], ["temperature_2m", "precipitation_probability", "weather_code"]),
        // Du bao cac ngay toi: tam dung cao/thap + mua cua tung ngay.
        [Metric.DailyForecast] = ([], ["temperature_2m_max", "temperature_2m_min", "precipitation_probability_max"], []),
        [Metric.SunriseSunset] = ([], ["sunrise", "sunset"], []),
    };

    /// <summary>
    /// Bo bien CO DINH cho man hinh Thoi tiet cua app, khong phu thuoc thong so bat cua the.
    /// 23 bien -> 2,3 luot/request (Open-Meteo tinh request &gt; 10 bien theo phan le). App lay theo yeu cau,
    /// 1 dia diem/request, tach khoi chu ky cua provider -> quota widget khong doi.
    /// Da kiem bang request that 2026-12-24: API nhan du 23 bien.
    /// </summary>
    public static OpenMeteoVariableSet Detail { get; } = new(
        ["temperature_2m", "apparent_temperature", "weather_code", "is_day", "relative_humidity_2m",
         "wind_speed_10m", "wind_direction_10m", "wind_gusts_10m", "pressure_msl", "uv_index",
         "dew_point_2m", "visibility"],
        ["weather_code", "temperature_2m_max", "temperature_2m_min", "precipitation_probability_max",
         "sunrise", "sunset", "uv_index_max"],
        ["temperature_2m", "weather_code", "precipitation_probability", "is_day"]);

    public static OpenMeteoVariableSet For(IEnumerable<Metric> metrics)
    {
        var enabled = metrics.ToHashSet();
        var current = new List<string>(AlwaysCurrent);
        var daily = new List<string>();
        var hourly = new List<string>();
        foreach (var metric in Enum.GetValues<Metric>())
        {
            if (!enabled.Contains(metric) || !PerMetric.TryGetValue(metric, out var v)) continue;
            AddNew(current, v.Current);
            AddNew(daily, v.Daily);
            AddNew(hourly, v.Hourly);
        }
        return new OpenMeteoVariableSet(current, daily, hourly);
    }

    private static void AddNew(List<string> list, string[] items)
    {
        foreach (var item in items)
            if (!list.Contains(item)) list.Add(item);
    }
}
