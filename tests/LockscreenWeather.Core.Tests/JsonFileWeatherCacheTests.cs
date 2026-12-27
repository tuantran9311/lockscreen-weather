namespace LockscreenWeather.Core.Tests;

// Seam 4: JSON cache on disk (real temporary folder).
public class JsonFileWeatherCacheTests
{
    private static WeatherSnapshot SampleSnapshot(double temperature) => new(
        "Asia/Bangkok",
        25200,
        new CurrentConditions(DateTimeOffset.Parse("2026-12-22T19:45:00+07:00"), temperature, 15.3, 3, 80, 8.1, 72, 1018.7, 0.0, false),
        [new DailyForecast(new DateOnly(2026, 12, 22), 19.0, 10.5, 0,
            DateTimeOffset.Parse("2026-12-22T06:29:14+07:00"), DateTimeOffset.Parse("2026-12-22T17:20:31+07:00"))],
        [new HourlyForecast(DateTimeOffset.Parse("2026-12-22T19:00:00+07:00"), 15.8, 0, 2)]);

    [Fact]
    public void Saved_weather_reads_back_with_fetch_time_and_place_local_times()
    {
        using var dir = new TempDir();
        var fetchedAt = DateTimeOffset.Parse("2026-12-22T12:46:00Z");

        new JsonFileWeatherCache(dir.Path).Save("bangkok", SampleSnapshot(15.7), fetchedAt);
        var loaded = new JsonFileWeatherCache(dir.Path).TryLoad("bangkok");

        Assert.NotNull(loaded);
        Assert.Equal(fetchedAt, loaded.FetchedAt);
        Assert.Equal(15.7, loaded.Weather.Current.Temperature);
        Assert.Equal(TimeSpan.FromHours(7), loaded.Weather.Current.ObservedAt.Offset);
        Assert.Equal(DateTimeOffset.Parse("2026-12-22T06:29:14+07:00"), loaded.Weather.Today!.Sunrise);
        Assert.Equal(15.8, Assert.Single(loaded.Weather.Hourly).Temperature);
    }

    [Fact]
    public void Each_place_has_its_own_entry()
    {
        using var dir = new TempDir();
        var cache = new JsonFileWeatherCache(dir.Path);
        var at = DateTimeOffset.Parse("2026-12-22T12:46:00Z");

        cache.Save("bangkok", SampleSnapshot(15.7), at);
        cache.Save("tokyo/../x", SampleSnapshot(5.3), at);

        Assert.Equal(15.7, cache.TryLoad("bangkok")!.Weather.Current.Temperature);
        Assert.Equal(5.3, cache.TryLoad("tokyo/../x")!.Weather.Current.Temperature);
        // The Id is user data: it must not create files outside the cache folder.
        Assert.All(Directory.GetFiles(dir.Path, "*", SearchOption.AllDirectories),
            f => Assert.Equal(dir.Path, Path.GetDirectoryName(f)));
    }

    [Fact]
    public void Missing_or_corrupt_entry_reads_as_no_cache()
    {
        using var dir = new TempDir();
        var cache = new JsonFileWeatherCache(dir.Path);
        cache.Save("bangkok", SampleSnapshot(15.7), DateTimeOffset.Parse("2026-12-22T12:46:00Z"));

        Assert.Null(cache.TryLoad("never-saved"));

        foreach (var f in Directory.GetFiles(dir.Path)) File.WriteAllText(f, "{ khong phai json");
        Assert.Null(cache.TryLoad("bangkok"));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"FetchedAt\":\"2026-12-22T12:46:00+00:00\"}")]
    [InlineData("{\"FetchedAt\":\"2026-12-22T12:46:00+00:00\",\"Weather\":{\"TimeZoneId\":\"Asia/Bangkok\"}}")]
    public void Valid_json_with_missing_fields_reads_as_no_cache(string json)
    {
        using var dir = new TempDir();
        var cache = new JsonFileWeatherCache(dir.Path);
        cache.Save("bangkok", SampleSnapshot(15.7), DateTimeOffset.Parse("2026-12-22T12:46:00Z"));
        foreach (var f in Directory.GetFiles(dir.Path)) File.WriteAllText(f, json);

        Assert.Null(cache.TryLoad("bangkok"));
    }
}
