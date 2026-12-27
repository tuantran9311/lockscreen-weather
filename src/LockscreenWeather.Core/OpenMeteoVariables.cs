namespace LockscreenWeather.Core;

/// <summary>Open-Meteo variables to request, split by block.</summary>
public sealed record OpenMeteoVariableSet(
    IReadOnlyList<string> Current,
    IReadOnlyList<string> Daily,
    IReadOnlyList<string> Hourly)
{
    /// <summary>Total number of variables. Open-Meteo counts a request with &gt; 10 variables as several calls (fractionally).</summary>
    public int Count => Current.Count + Daily.Count + Hourly.Count;
}

/// <summary>
/// List of variables built from the metrics that are on.
/// The required variables (temperature, weather code) + is_day for choosing the day/night icon are always requested.
/// </summary>
public static class OpenMeteoVariables
{
    private static readonly string[] AlwaysCurrent = ["temperature_2m", "weather_code", "is_day"];

    // Order = order of the Metric enum, to keep the URL stable.
    private static readonly Dictionary<Metric, (string[] Current, string[] Daily, string[] Hourly)> PerMetric = new()
    {
        [Metric.FeelsLike] = (["apparent_temperature"], [], []),
        [Metric.HighLow] = ([], ["temperature_2m_max", "temperature_2m_min"], []),
        [Metric.Humidity] = (["relative_humidity_2m"], [], []),
        [Metric.Wind] = (["wind_speed_10m", "wind_direction_10m"], [], []),
        [Metric.Pressure] = (["pressure_msl"], [], []),
        [Metric.UvIndex] = (["uv_index"], [], []),
        // Decision of 22 December: chance of rain = maximum of the displayed day.
        [Metric.PrecipitationChance] = ([], ["precipitation_probability_max"], []),
        [Metric.HourlyForecast] = ([], [], ["temperature_2m", "precipitation_probability", "weather_code"]),
        // Forecast of the coming days: for now, high/low + rain of each day.
        [Metric.DailyForecast] = ([], ["temperature_2m_max", "temperature_2m_min", "precipitation_probability_max"], []),
        [Metric.SunriseSunset] = ([], ["sunrise", "sunset"], []),
    };

    /// <summary>
    /// FIXED set of variables for the Weather screen of the app, independent of the metrics that are on for the card.
    /// 23 variables -> 2.3 calls/request (Open-Meteo counts a request with &gt; 10 variables fractionally). The app fetches on demand,
    /// 1 place/request, separate from the interval of the provider -> the widget quota does not change.
    /// Checked with a real request on 2026-12-24: the API accepts all 23 variables.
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
