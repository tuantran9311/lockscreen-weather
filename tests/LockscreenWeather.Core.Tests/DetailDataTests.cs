using System.Net;

namespace LockscreenWeather.Core.Tests;

// detail data for the Weather screen. The fixture forecast-detail.json is a REAL response
//: 23 variables, 24 hours from the current hour, 10 days, Bangkok (Asia/Bangkok, +07:00).
public class DetailParserTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-24T17:40:00+07:00");
    private static readonly Place Bangkok = new("bangkok", 13.754, 100.5014);

    internal static async Task<PlaceWeatherResult> FetchFixture(TempDir dir, DateTimeOffset? now = null)
    {
        var http = new FakeHttpHandler().RespondWithFixture("forecast-detail.json");
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(Path.Combine(dir.Path, "cache")), new FixedTimeProvider(now ?? Now));
        return await service.FetchDetailAsync(Bangkok, new JsonFileWeatherCache(Path.Combine(dir.Path, "cache-detail")));
    }

    [Fact]
    public async Task Real_detail_response_has_24_hours_10_days_and_every_chip_field()
    {
        using var dir = new TempDir();
        var w = (await FetchFixture(dir)).Weather!;

        Assert.Equal(24, w.Hourly.Count);
        Assert.Equal(10, w.Days.Count);
        // forecast_hours counts from the CURRENT HOUR: first hour = 17:00 for an observation at 17:30.
        Assert.Equal(DateTimeOffset.Parse("2026-12-24T17:00:00+07:00"), w.Hourly[0].Time);
        Assert.Equal(DateTimeOffset.Parse("2026-12-24T17:30:00+07:00"), w.Current.ObservedAt);

        var c = w.Current;
        Assert.Equal((19.3, 20.6, 1, 81), (c.Temperature, c.ApparentTemperature, c.WeatherCode, c.RelativeHumidity));
        Assert.Equal((5.0, 64, 9.4), (c.WindSpeedKmh, c.WindDirectionDegrees, c.WindGustsKmh));
        Assert.Equal((1018.3, 0.0, 15.9, 13360.0), (c.PressureHpa, c.UvIndex, c.DewPoint, c.VisibilityMeters));
        Assert.False(c.IsDay);

        var today = w.Days[0];
        Assert.Equal(new DateOnly(2026, 12, 24), today.Date);
        Assert.Equal((3, 20.5, 15.1, 4, 4.8), (today.WeatherCode, today.TemperatureMax, today.TemperatureMin, today.PrecipitationProbabilityMax, today.UvIndexMax));
        Assert.Equal("06:30", today.Sunrise!.Value.ToString("HH:mm"));
        Assert.Equal(TimeSpan.FromHours(7), today.Sunrise.Value.Offset);
        Assert.Equal(new DateOnly(2027, 1, 2), w.Days[^1].Date);
    }

    [Fact]
    public async Task Hourly_is_day_follows_the_api_so_night_hours_get_night_icons()
    {
        using var dir = new TempDir();
        var w = (await FetchFixture(dir)).Weather!;

        Assert.True(w.Hourly[0].IsDay);   // 17:00
        Assert.False(w.Hourly[1].IsDay);  // 18:00
        Assert.True(w.Hourly[14].IsDay);  // 07:00 the next day
        Assert.Equal("crescent_moon", WeatherIcons.ImageFor(w.Hourly[1].WeatherCode!.Value, w.Hourly[1].IsDay));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"abc\"")]
    [InlineData("true")]
    public async Task Bad_new_fields_become_null_alone_without_breaking_the_snapshot(string bad)
    {
        string body = Fixtures.Read("forecast-detail.json")
            .Replace("\"wind_gusts_10m\":9.4", $"\"wind_gusts_10m\":{bad}")
            .Replace("\"dew_point_2m\":15.9", $"\"dew_point_2m\":{bad}")
            .Replace("\"visibility\":13360.00", $"\"visibility\":{bad}")
            .Replace("\"uv_index_max\":[4.80,", $"\"uv_index_max\":[{bad},");
        Assert.DoesNotContain("\"visibility\":13360.00", body); // the replacement really happened
        var http = new FakeHttpHandler().RespondWithBody(body);
        using var dir = new TempDir();
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now));

        var r = await service.FetchDetailAsync(Bangkok, new JsonFileWeatherCache(Path.Combine(dir.Path, "detail")));

        Assert.Equal(Freshness.Fresh, r.Freshness);
        var c = r.Weather!.Current;
        Assert.Equal((null, null, null), (c.WindGustsKmh, c.DewPoint, c.VisibilityMeters));
        Assert.Null(r.Weather.Days[0].UvIndexMax);
        Assert.Equal(2.55, r.Weather.Days[1].UvIndexMax);
        Assert.Equal(19.3, c.Temperature);
    }
}

public class DetailRequestTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-24T10:40:00Z");
    private static readonly Place Bangkok = new("bangkok", 13.754, 100.5014);

    [Fact]
    public async Task Detail_request_asks_23_fixed_variables_10_days_24_hours_for_one_place()
    {
        var http = new FakeHttpHandler().RespondWithFixture("forecast-detail.json");
        using var dir = new TempDir();
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now));

        await service.FetchDetailAsync(Bangkok, new JsonFileWeatherCache(Path.Combine(dir.Path, "detail")));

        var q = System.Web.HttpUtility.ParseQueryString(Assert.Single(http.Requests).Query);
        Assert.Equal("13.754", q["latitude"]);
        Assert.Equal("100.5014", q["longitude"]);
        Assert.Equal("10", q["forecast_days"]);
        Assert.Equal("24", q["forecast_hours"]);
        Assert.Equal(("auto", "unixtime"), (q["timezone"], q["timeformat"]));
        var current = q["current"]!.Split(',');
        var hourly = q["hourly"]!.Split(',');
        var daily = q["daily"]!.Split(',');
        Assert.Equal(23, current.Length + hourly.Length + daily.Length);
        Assert.Equal(OpenMeteoVariables.Detail.Current, current);
        Assert.Equal(OpenMeteoVariables.Detail.Hourly, hourly);
        Assert.Equal(OpenMeteoVariables.Detail.Daily, daily);
        Assert.Contains("visibility", current);
        Assert.Contains("uv_index_max", daily);
        Assert.Contains("is_day", hourly);
    }

    [Fact]
    public async Task Detail_is_saved_in_the_detail_cache_and_never_in_the_widget_cache()
    {
        var http = new FakeHttpHandler().RespondWithFixture("forecast-detail.json");
        using var dir = new TempDir();
        var widgetCache = new JsonFileWeatherCache(Path.Combine(dir.Path, "cache"));
        var detailCache = new JsonFileWeatherCache(Path.Combine(dir.Path, "cache-detail"));
        var service = new WeatherService(new HttpClient(http), widgetCache, new FixedTimeProvider(Now));

        await service.FetchDetailAsync(Bangkok, detailCache);

        Assert.Null(widgetCache.TryLoad("bangkok"));
        Assert.False(Directory.Exists(Path.Combine(dir.Path, "cache")));
        var saved = detailCache.TryLoad("bangkok");
        Assert.NotNull(saved);
        Assert.Equal(Now, saved.FetchedAt);
        Assert.Equal(24, saved.Weather.Hourly.Count);
        Assert.Equal(13360.0, saved.Weather.Current.VisibilityMeters);
    }

    [Fact]
    public async Task Api_rejection_is_a_data_error_from_the_detail_cache_without_retry()
    {
        using var dir = new TempDir();
        var detailCache = new JsonFileWeatherCache(Path.Combine(dir.Path, "cache-detail"));
        var first = new FakeHttpHandler().RespondWithFixture("forecast-detail.json");
        await new WeatherService(new HttpClient(first), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now)).FetchDetailAsync(Bangkok, detailCache);

        var http = new FakeHttpHandler().RespondWithFixture("forecast-error-400.json", HttpStatusCode.BadRequest);
        var later = Now.AddHours(2);
        var r = await new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(later)).FetchDetailAsync(Bangkok, detailCache);

        Assert.Single(http.Requests);
        Assert.Equal((Freshness.FromCache, RefreshFailure.ApiRejected), (r.Freshness, r.Failure));
        Assert.Equal(Now, r.FetchedAt);
        Assert.False(string.IsNullOrWhiteSpace(r.Error));
    }

    [Fact]
    public async Task Server_error_is_retried_once_then_offline_from_the_detail_cache()
    {
        using var dir = new TempDir();
        var detailCache = new JsonFileWeatherCache(Path.Combine(dir.Path, "cache-detail"));
        await new WeatherService(new HttpClient(new FakeHttpHandler().RespondWithFixture("forecast-detail.json")),
            new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now)).FetchDetailAsync(Bangkok, detailCache);

        var http = new FakeHttpHandler().RespondWithStatus(HttpStatusCode.ServiceUnavailable).RespondWithStatus(HttpStatusCode.ServiceUnavailable);
        var r = await new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(Now.AddHours(1))).FetchDetailAsync(Bangkok, detailCache);

        Assert.Equal(2, http.Requests.Count);
        Assert.Equal((Freshness.FromCache, RefreshFailure.Network), (r.Freshness, r.Failure));
    }

    [Fact]
    public async Task Network_failure_without_any_detail_cache_is_no_data_even_if_the_widget_cache_exists()
    {
        using var dir = new TempDir();
        var widgetCache = new JsonFileWeatherCache(Path.Combine(dir.Path, "cache"));
        // The widget cache has data but must NOT be used as the detail cache.
        await new WeatherService(new HttpClient(new FakeHttpHandler().RespondWithFixture("forecast-single.json")), widgetCache,
            new FixedTimeProvider(Now)).RefreshAsync([new Place("bangkok", 13.754, 100.5014)], TestMetrics.SpecDefaults);

        var http = new FakeHttpHandler().FailWithNetworkError().FailWithNetworkError();
        var r = await new WeatherService(new HttpClient(http), widgetCache, new FixedTimeProvider(Now))
            .FetchDetailAsync(Bangkok, new JsonFileWeatherCache(Path.Combine(dir.Path, "cache-detail")));

        Assert.Equal((Freshness.NoData, RefreshFailure.Network), (r.Freshness, r.Failure));
        Assert.Null(r.Weather);
    }
}

// A cache written by 0.3.1.0 (before the model had the new fields) can still be read; new fields = null.
public class CacheCompatibilityTests
{
    private const string CacheFrom0310 = """
    {"FetchedAt":"2026-12-24T09:55:28+00:00","Weather":{"TimeZoneId":"Asia/Bangkok","UtcOffsetSeconds":25200,
     "Current":{"ObservedAt":"2026-12-24T16:45:00+07:00","Temperature":19.6,"ApparentTemperature":null,"WeatherCode":1,
       "RelativeHumidity":null,"WindSpeedKmh":null,"WindDirectionDegrees":null,"PressureHpa":null,"UvIndex":null,"IsDay":true},
     "Days":[{"Date":"2026-12-24","TemperatureMax":20.5,"TemperatureMin":15.1,"PrecipitationProbabilityMax":4,"Sunrise":null,"Sunset":null}],
     "Hourly":[{"Time":"2026-12-24T17:00:00+07:00","Temperature":19.8,"PrecipitationProbability":0,"WeatherCode":2}]}}
    """;

    [Fact]
    public void Cache_written_by_0_3_1_0_still_loads_with_new_fields_null()
    {
        using var dir = new TempDir();
        var cache = new JsonFileWeatherCache(dir.Path);
        cache.Save("x", new WeatherSnapshot("UTC", 0, new CurrentConditions(DateTimeOffset.UnixEpoch, 1, null, 0, null, null, null, null, null, null), [], []), DateTimeOffset.UnixEpoch);
        string file = Directory.GetFiles(dir.Path).Single();
        File.WriteAllText(file, CacheFrom0310);

        var loaded = cache.TryLoad("x");

        Assert.NotNull(loaded);
        Assert.Equal(19.6, loaded.Weather.Current.Temperature);
        Assert.Equal((null, null, null), (loaded.Weather.Current.WindGustsKmh, loaded.Weather.Current.DewPoint, loaded.Weather.Current.VisibilityMeters));
        Assert.Equal((null, null), (loaded.Weather.Days[0].WeatherCode, loaded.Weather.Days[0].UvIndexMax));
        Assert.Null(loaded.Weather.Hourly[0].IsDay);
        Assert.Equal(20.5, loaded.Weather.Days[0].TemperatureMax);
    }
}
