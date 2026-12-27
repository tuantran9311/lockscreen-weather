namespace LockscreenWeather.Core.Tests;

// Seam 1: WeatherService.RefreshAsync. Fake HTTP returns recorded real responses; the cache is real files in a temporary folder.
public class WeatherServiceTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-22T12:46:00Z");
    private static readonly Place Bangkok = new("bangkok", 13.754, 100.5014);

    [Fact]
    public async Task Refresh_one_place_returns_fresh_weather_in_the_place_time_zone()
    {
        var http = new FakeHttpHandler().RespondWithFixture("forecast-single.json");
        using var dir = new TempDir();
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now));

        var results = await service.RefreshAsync([Bangkok], TestMetrics.All);

        var r = Assert.Single(results);
        Assert.Equal("bangkok", r.PlaceId);
        Assert.Equal(Freshness.Fresh, r.Freshness);
        Assert.Equal(Now, r.FetchedAt);
        Assert.NotNull(r.Weather);
        Assert.Equal("Asia/Bangkok", r.Weather.TimeZoneId);
        Assert.Equal(15.7, r.Weather.Current.Temperature);
        Assert.Equal(15.3, r.Weather.Current.ApparentTemperature);
        Assert.Equal(3, r.Weather.Current.WeatherCode);
        // 1797943500 = 2026-12-22 19:45 in Bangkok (+07:00), computed by hand from the fixture.
        Assert.Equal(DateTimeOffset.Parse("2026-12-22T19:45:00+07:00"), r.Weather.Current.ObservedAt);
    }

    [Fact]
    public async Task Refresh_four_places_uses_one_request_and_keeps_order_and_each_place_time_zone()
    {
        var http = new FakeHttpHandler().RespondWithFixture("forecast-multi.json");
        using var dir = new TempDir();
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now));
        Place[] places =
        [
            Bangkok,
            new("tokyo", 35.6895, 139.6917),
            new("newyork", 40.7128, -74.006),
            new("sydney", -33.8688, 151.2093),
        ];

        var results = await service.RefreshAsync(places, TestMetrics.All);

        var uri = Assert.Single(http.Requests);
        Assert.Contains("latitude=13.754,35.6895,40.7128,-33.8688", uri.Query);
        Assert.Contains("longitude=100.5014,139.6917,-74.006,151.2093", uri.Query);
        Assert.Equal(["bangkok", "tokyo", "newyork", "sydney"], results.Select(r => r.PlaceId));
        Assert.All(results, r => Assert.Equal(Freshness.Fresh, r.Freshness));
        // The same moment 1797943500, different local times (computed by hand).
        Assert.Equal(DateTimeOffset.Parse("2026-12-22T21:45:00+09:00"), results[1].Weather!.Current.ObservedAt);
        Assert.Equal(DateTimeOffset.Parse("2026-12-22T07:45:00-05:00"), results[2].Weather!.Current.ObservedAt);
        Assert.Equal(DateTimeOffset.Parse("2026-12-22T23:45:00+11:00"), results[3].Weather!.Current.ObservedAt);
        Assert.Equal([15.7, 5.3, 0.2, 22.3], results.Select(r => r.Weather!.Current.Temperature));
    }

    [Fact]
    public async Task Refresh_reads_every_toggleable_field_with_times_in_the_place_time_zone()
    {
        var http = new FakeHttpHandler().RespondWithFixture("forecast-single.json");
        using var dir = new TempDir();
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now));

        var w = (await service.RefreshAsync([Bangkok], TestMetrics.All))[0].Weather!;

        // Values from the fixture forecast-single.json.
        Assert.Equal(80, w.Current.RelativeHumidity);
        Assert.Equal(8.1, w.Current.WindSpeedKmh);
        Assert.Equal(72, w.Current.WindDirectionDegrees);
        Assert.Equal(1018.7, w.Current.PressureHpa);
        Assert.Equal(0.0, w.Current.UvIndex);

        Assert.Equal(new DateOnly(2026, 12, 22), w.Today!.Date);
        Assert.Equal(19.0, w.Today!.TemperatureMax);
        Assert.Equal(10.5, w.Today!.TemperatureMin);
        Assert.Equal(0, w.Today!.PrecipitationProbabilityMax);
        Assert.Equal(DateTimeOffset.Parse("2026-12-22T06:29:14+07:00"), w.Today!.Sunrise);
        Assert.Equal(DateTimeOffset.Parse("2026-12-22T17:20:31+07:00"), w.Today!.Sunset);

        Assert.Equal(2, w.Days.Count);
        Assert.Equal(new DateOnly(2026, 12, 23), w.Days[1].Date);
        Assert.Equal(10, w.Days[1].PrecipitationProbabilityMax);

        Assert.Equal(12, w.Hourly.Count);
        Assert.Equal(DateTimeOffset.Parse("2026-12-22T19:00:00+07:00"), w.Hourly[0].Time);
        Assert.Equal(DateTimeOffset.Parse("2026-12-23T06:00:00+07:00"), w.Hourly[11].Time);
        Assert.Equal(15.8, w.Hourly[0].Temperature);
        Assert.Equal(2, w.Hourly[9].PrecipitationProbability);
        Assert.Equal(2, w.Hourly[0].WeatherCode);
    }

    [Fact]
    public async Task Offline_refresh_returns_last_cached_weather_flagged_stale_with_its_original_fetch_time()
    {
        using var dir = new TempDir();
        var clock = new FixedTimeProvider(Now);
        var http = new FakeHttpHandler()
            .RespondWithFixture("forecast-single.json")
            .FailWithNetworkError().FailWithNetworkError();
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), clock);
        await service.RefreshAsync([Bangkok], TestMetrics.All);

        clock.Now = Now.AddHours(3);
        var r = Assert.Single(await service.RefreshAsync([Bangkok], TestMetrics.All));

        Assert.Equal(Freshness.FromCache, r.Freshness);
        Assert.Equal(Now, r.FetchedAt);
        Assert.Equal(15.7, r.Weather!.Current.Temperature);
        Assert.NotNull(r.Error);
    }

    [Fact]
    public async Task Offline_refresh_without_any_cache_returns_no_data_result_instead_of_throwing()
    {
        using var dir = new TempDir();
        var http = new FakeHttpHandler().FailWithNetworkError().FailWithNetworkError();
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now));

        var results = await service.RefreshAsync([Bangkok, new Place("tokyo", 35.6895, 139.6917)], TestMetrics.All);

        Assert.Equal(["bangkok", "tokyo"], results.Select(r => r.PlaceId));
        Assert.All(results, r =>
        {
            Assert.Equal(Freshness.NoData, r.Freshness);
            Assert.Null(r.Weather);
            Assert.Null(r.FetchedAt);
        });
    }

    [Fact]
    public async Task A_transient_network_error_is_retried_once_and_the_retry_result_is_used()
    {
        using var dir = new TempDir();
        var http = new FakeHttpHandler().FailWithNetworkError().RespondWithFixture("forecast-single.json");
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now));

        var r = Assert.Single(await service.RefreshAsync([Bangkok], TestMetrics.All));

        Assert.Equal(Freshness.Fresh, r.Freshness);
        Assert.Equal(2, http.Requests.Count);
    }

    [Fact]
    public async Task At_most_one_retry_per_refresh()
    {
        using var dir = new TempDir();
        var http = new FakeHttpHandler()
            .FailWithNetworkError().FailWithNetworkError()
            .RespondWithFixture("forecast-single.json");
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now));

        var r = Assert.Single(await service.RefreshAsync([Bangkok], TestMetrics.All));

        Assert.Equal(Freshness.NoData, r.Freshness);
        Assert.Equal(2, http.Requests.Count);
    }

    [Fact]
    public async Task An_api_400_error_is_not_retried_and_its_reason_is_reported()
    {
        using var dir = new TempDir();
        var http = new FakeHttpHandler()
            .RespondWithFixture("forecast-error-400.json", System.Net.HttpStatusCode.BadRequest)
            .RespondWithFixture("forecast-single.json");
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now));

        var r = Assert.Single(await service.RefreshAsync([Bangkok], TestMetrics.All));

        Assert.Equal(Freshness.NoData, r.Freshness);
        Assert.Single(http.Requests);
        Assert.Contains("Cannot initialize", r.Error);
    }

    [Fact]
    public async Task A_server_5xx_error_is_retried_once()
    {
        using var dir = new TempDir();
        var http = new FakeHttpHandler()
            .RespondWithStatus(System.Net.HttpStatusCode.ServiceUnavailable)
            .RespondWithFixture("forecast-single.json");
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now));

        var r = Assert.Single(await service.RefreshAsync([Bangkok], TestMetrics.All));

        Assert.Equal(Freshness.Fresh, r.Freshness);
        Assert.Equal(2, http.Requests.Count);
    }

    [Fact]
    public async Task Refresh_still_returns_fresh_weather_when_the_cache_cannot_be_written()
    {
        using var dir = new TempDir();
        string notADirectory = Path.Combine(dir.Path, "la-file");
        File.WriteAllText(notADirectory, "x"); // the cache folder points to a file -> writing the cache fails
        var http = new FakeHttpHandler().RespondWithFixture("forecast-single.json");
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(notADirectory), new FixedTimeProvider(Now));

        var r = Assert.Single(await service.RefreshAsync([Bangkok], TestMetrics.All));

        Assert.Equal(Freshness.Fresh, r.Freshness);
        Assert.Equal(15.7, r.Weather!.Current.Temperature);
    }

    [Fact]
    public async Task Offline_refresh_with_a_locked_cache_file_returns_no_data_instead_of_throwing()
    {
        using var dir = new TempDir();
        var clock = new FixedTimeProvider(Now);
        var http = new FakeHttpHandler().RespondWithFixture("forecast-single.json").FailWithNetworkError().FailWithNetworkError();
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), clock);
        await service.RefreshAsync([Bangkok], TestMetrics.All);

        string cacheFile = Assert.Single(Directory.GetFiles(dir.Path));
        using var lockHandle = new FileStream(cacheFile, FileMode.Open, FileAccess.Read, FileShare.None);
        var r = Assert.Single(await service.RefreshAsync([Bangkok], TestMetrics.All));

        Assert.Equal(Freshness.NoData, r.Freshness);
    }

    [Fact]
    public async Task Unexpected_value_type_in_a_required_field_falls_back_instead_of_throwing()
    {
        // Variant of the real fixture: the temperature (required field) is a string.
        string body = Fixtures.Read("forecast-single.json").Replace("\"temperature_2m\":15.7", "\"temperature_2m\":\"15.7\"");
        Assert.Contains("\"15.7\"", body);
        using var dir = new TempDir();
        var http = new FakeHttpHandler().RespondWithBody(body).RespondWithBody(body);
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now));

        var r = Assert.Single(await service.RefreshAsync([Bangkok], TestMetrics.All));

        Assert.Equal(Freshness.NoData, r.Freshness);
        Assert.Equal(RefreshFailure.InvalidResponse, r.Failure);
        Assert.NotNull(r.Error);
    }

    // --- tolerating errors field by field ---

    private static async Task<PlaceWeatherResult> RefreshWithBodyAsync(string body)
    {
        using var dir = new TempDir();
        var http = new FakeHttpHandler().RespondWithBody(body);
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now));
        return Assert.Single(await service.RefreshAsync([Bangkok], TestMetrics.All));
    }

    [Fact]
    public async Task A_null_optional_field_only_drops_that_field_and_the_refresh_stays_fresh()
    {
        string body = Fixtures.Read("forecast-single.json").Replace("\"uv_index\":0.00", "\"uv_index\":null");
        Assert.Contains("\"uv_index\":null", body);

        var r = await RefreshWithBodyAsync(body);

        Assert.Equal(Freshness.Fresh, r.Freshness);
        Assert.Equal(RefreshFailure.None, r.Failure);
        Assert.Null(r.Weather!.Current.UvIndex);
        Assert.Equal(15.7, r.Weather.Current.Temperature);
        Assert.Equal(80, r.Weather.Current.RelativeHumidity);
    }

    [Fact]
    public async Task Optional_fields_with_a_wrong_type_or_missing_are_dropped_one_by_one()
    {
        string body = Fixtures.Read("forecast-single.json")
            .Replace("\"relative_humidity_2m\":80", "\"relative_humidity_2m\":\"80\"")
            .Replace(",\"pressure_msl\":1018.7", "")
            .Replace("\"temperature_2m_max\":[19.0,18.9]", "\"temperature_2m_max\":[null,18.9]");

        var r = await RefreshWithBodyAsync(body);

        Assert.Equal(Freshness.Fresh, r.Freshness);
        var w = r.Weather!;
        Assert.Null(w.Current.RelativeHumidity);
        Assert.Null(w.Current.PressureHpa);
        Assert.Equal(8.1, w.Current.WindSpeedKmh);
        Assert.Null(w.Days[0].TemperatureMax);
        Assert.Equal(10.5, w.Days[0].TemperatureMin);
        Assert.Equal(18.9, w.Days[1].TemperatureMax);
    }

    [Fact]
    public async Task A_whole_number_sent_as_decimal_is_still_read()
    {
        string body = Fixtures.Read("forecast-single.json").Replace("\"relative_humidity_2m\":80", "\"relative_humidity_2m\":80.4");

        var r = await RefreshWithBodyAsync(body);

        Assert.Equal(Freshness.Fresh, r.Freshness);
        Assert.Equal(80, r.Weather!.Current.RelativeHumidity);
    }

    [Theory]
    [InlineData("\"temperature_2m\":15.7", "\"temperature_2m\":null")]
    [InlineData("\"weather_code\":3,\"relative", "\"weather_code\":null,\"relative")]
    [InlineData("\"timezone\":\"Asia/Bangkok\"", "\"timezone\":null")]
    public async Task A_missing_required_field_falls_back_to_cache(string from, string to)
    {
        string body = Fixtures.Read("forecast-single.json").Replace(from, to);
        Assert.Contains(to, body);
        using var dir = new TempDir();
        var clock = new FixedTimeProvider(Now);
        var http = new FakeHttpHandler().RespondWithFixture("forecast-single.json").RespondWithBody(body);
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), clock);
        await service.RefreshAsync([Bangkok], TestMetrics.All);

        clock.Now = Now.AddMinutes(30);
        var r = Assert.Single(await service.RefreshAsync([Bangkok], TestMetrics.All));

        Assert.Equal(Freshness.FromCache, r.Freshness);
        Assert.Equal(Now, r.FetchedAt);
        Assert.Equal(RefreshFailure.InvalidResponse, r.Failure);
    }

    [Fact]
    public async Task A_response_without_daily_or_hourly_blocks_is_still_fresh()
    {
        using var doc = System.Text.Json.JsonDocument.Parse(Fixtures.Read("forecast-single.json"));
        var node = System.Text.Json.Nodes.JsonNode.Parse(doc.RootElement.GetRawText())!.AsObject();
        node.Remove("daily");
        node.Remove("hourly");

        var r = await RefreshWithBodyAsync(node.ToJsonString());

        Assert.Equal(Freshness.Fresh, r.Freshness);
        Assert.Empty(r.Weather!.Days);
        Assert.Empty(r.Weather.Hourly);
        Assert.Null(r.Weather.Today);
    }

    [Fact]
    public async Task Failure_kind_separates_api_rejection_from_network_errors()
    {
        using var dir = new TempDir();
        var http = new FakeHttpHandler()
            .RespondWithFixture("forecast-error-400.json", System.Net.HttpStatusCode.BadRequest)
            .FailWithNetworkError().FailWithNetworkError();
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now));

        var api = Assert.Single(await service.RefreshAsync([Bangkok], TestMetrics.All));
        var net = Assert.Single(await service.RefreshAsync([Bangkok], TestMetrics.All));

        Assert.Equal(RefreshFailure.ApiRejected, api.Failure);
        Assert.Equal(RefreshFailure.Network, net.Failure);
    }

    // --- list of variables built from the metrics that are on ---

    private static async Task<string> QueryForAsync(IReadOnlyCollection<Metric> metrics)
    {
        var http = new FakeHttpHandler().RespondWithFixture("forecast-single.json");
        using var dir = new TempDir();
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now));
        await service.RefreshAsync([Bangkok], metrics);
        return Uri.UnescapeDataString(Assert.Single(http.Requests).Query);
    }

    private static string Param(string query, string name) =>
        query.TrimStart('?').Split('&').Select(p => p.Split('=', 2)).SingleOrDefault(p => p[0] == name)?[1] ?? "";

    [Fact]
    public async Task Spec_default_metrics_ask_for_six_variables_and_no_hourly_data()
    {
        string q = await QueryForAsync(TestMetrics.SpecDefaults);

        Assert.Equal("temperature_2m,weather_code,is_day", Param(q, "current"));
        Assert.Equal("temperature_2m_max,temperature_2m_min,precipitation_probability_max", Param(q, "daily"));
        Assert.Equal("", Param(q, "hourly"));
        Assert.DoesNotContain("forecast_hours", q);
        Assert.Contains("forecast_days=2", q);
        Assert.Equal(6, OpenMeteoVariables.For(TestMetrics.SpecDefaults).Count);
    }

    [Fact]
    public async Task Only_temperature_still_asks_for_the_required_variables_and_no_daily_block()
    {
        string q = await QueryForAsync([Metric.Temperature]);

        Assert.Equal("temperature_2m,weather_code,is_day", Param(q, "current"));
        Assert.Equal("", Param(q, "daily"));
        Assert.DoesNotContain("forecast_days", q);
    }

    [Fact]
    public async Task Each_metric_adds_only_its_own_variables()
    {
        Assert.Equal("temperature_2m,weather_code,is_day,uv_index", Param(await QueryForAsync([Metric.UvIndex]), "current"));
        Assert.Equal("temperature_2m,weather_code,is_day,wind_speed_10m,wind_direction_10m", Param(await QueryForAsync([Metric.Wind]), "current"));
        Assert.Equal("sunrise,sunset", Param(await QueryForAsync([Metric.SunriseSunset]), "daily"));
        Assert.Equal("precipitation_probability_max", Param(await QueryForAsync([Metric.PrecipitationChance]), "daily"));
    }

    [Fact]
    public async Task Hourly_variables_are_asked_only_when_hourly_forecast_is_on()
    {
        string q = await QueryForAsync([Metric.Temperature, Metric.HourlyForecast]);

        Assert.Equal("temperature_2m,precipitation_probability,weather_code", Param(q, "hourly"));
        Assert.Contains("forecast_hours=12", q);
    }

    [Fact]
    public async Task Refresh_of_no_places_sends_no_request()
    {
        using var dir = new TempDir();
        var http = new FakeHttpHandler();
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now));

        Assert.Empty(await service.RefreshAsync([], TestMetrics.All));
        Assert.Empty(http.Requests);
    }

    [Fact]
    public async Task Refresh_of_more_than_four_places_is_rejected_before_any_request()
    {
        using var dir = new TempDir();
        var http = new FakeHttpHandler();
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now));
        var five = Enumerable.Range(0, 5).Select(i => new Place($"p{i}", 10 + i, 100 + i)).ToArray();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.RefreshAsync(five, TestMetrics.All));
        Assert.Empty(http.Requests);
    }

    [Fact]
    public async Task Refresh_with_every_metric_asks_for_local_times_unix_timestamps_and_all_seventeen_variables()
    {
        string q = await QueryForAsync(TestMetrics.All);

        Assert.Contains("timezone=auto", q);
        Assert.Contains("timeformat=unixtime", q);
        Assert.Equal("temperature_2m,weather_code,is_day,apparent_temperature,relative_humidity_2m,wind_speed_10m,wind_direction_10m,pressure_msl,uv_index", Param(q, "current"));
        Assert.Equal("temperature_2m_max,temperature_2m_min,precipitation_probability_max,sunrise,sunset", Param(q, "daily"));
        Assert.Equal("temperature_2m,precipitation_probability,weather_code", Param(q, "hourly"));
        Assert.Contains("forecast_days=2", q);
        Assert.Contains("forecast_hours=12", q);
        Assert.DoesNotContain("apikey", q, StringComparison.OrdinalIgnoreCase);
        // 17 variables: without the current precipitation_probability (the card uses the value of the day), plus is_day (day/night icon) -> still 17.
        Assert.Equal(17, OpenMeteoVariables.For(TestMetrics.All).Count);
    }
}
