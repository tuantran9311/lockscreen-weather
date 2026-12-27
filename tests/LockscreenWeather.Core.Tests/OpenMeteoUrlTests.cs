namespace LockscreenWeather.Core.Tests;

// Splitting off the adapter must not change a single character of the Open-Meteo request: the string below passed on the code before the split.
public class OpenMeteoUrlTests
{
    private static readonly Place[] Places = [new("a", 35.6895, 139.6917), new("b", -33.8688, 151.2093)];

    private static async Task<string> Card(Place[] places, Metric[] metrics)
    {
        using var dir = new TempDir();
        var http = new FakeHttpHandler().RespondWithStatus(System.Net.HttpStatusCode.BadRequest);
        await new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), TimeProvider.System).RefreshAsync(places, metrics);
        return Assert.Single(http.Requests).AbsoluteUri;
    }

    [Fact]
    public async Task Card_with_default_metrics() => Assert.Equal(
        "https://api.open-meteo.com/v1/forecast?latitude=35.6895,-33.8688&longitude=139.6917,151.2093&current=temperature_2m,weather_code,is_day" +
        "&daily=temperature_2m_max,temperature_2m_min,precipitation_probability_max&forecast_days=2&timezone=auto&timeformat=unixtime",
        await Card(Places, TestMetrics.SpecDefaults));

    [Fact]
    public async Task Card_with_every_metric() => Assert.Equal(
        "https://api.open-meteo.com/v1/forecast?latitude=35.6895&longitude=139.6917&current=temperature_2m,weather_code,is_day,apparent_temperature," +
        "relative_humidity_2m,wind_speed_10m,wind_direction_10m,pressure_msl,uv_index&daily=temperature_2m_max,temperature_2m_min,precipitation_probability_max,sunrise,sunset&forecast_days=2" +
        "&hourly=temperature_2m,precipitation_probability,weather_code&forecast_hours=12&timezone=auto&timeformat=unixtime",
        await Card(Places[..1], TestMetrics.All));

    [Fact]
    public async Task Detail()
    {
        using var dir = new TempDir();
        var http = new FakeHttpHandler().RespondWithStatus(System.Net.HttpStatusCode.BadRequest);
        var cache = new JsonFileWeatherCache(dir.Path);
        await new WeatherService(new HttpClient(http), cache, TimeProvider.System).FetchDetailAsync(Places[0], cache);
        Assert.Equal(
            "https://api.open-meteo.com/v1/forecast?latitude=35.6895&longitude=139.6917&current=temperature_2m,apparent_temperature,weather_code,is_day," +
            "relative_humidity_2m,wind_speed_10m,wind_direction_10m,wind_gusts_10m,pressure_msl,uv_index,dew_point_2m,visibility" +
            "&hourly=temperature_2m,weather_code,precipitation_probability,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min," +
            "precipitation_probability_max,sunrise,sunset,uv_index_max&forecast_days=10&forecast_hours=24&timezone=auto&timeformat=unixtime",
            Assert.Single(http.Requests).AbsoluteUri);
    }
}
