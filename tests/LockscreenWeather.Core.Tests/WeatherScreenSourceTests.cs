namespace LockscreenWeather.Core.Tests;

// chooses the data for the Weather screen.
// Shown at once: detail cache -> (none) widget cache (READ ONLY) -> NoData. Failed fetch: the content on screen does NOT go blank.
public class WeatherScreenSourceTests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-12-24T10:35:00Z"); // 17:35 Bangkok
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-24T17:40:00+07:00");
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(30);
    private static readonly TimeZoneInfo BangkokMachine = TimeZoneInfo.CreateCustomTimeZone("may+7", TimeSpan.FromHours(7), "may+7", "may+7");
    private static readonly PlaceConfig BangkokConfig = new("bangkok", "Bangkok", 13.754, 100.5014, "Asia/Bangkok", AppConfig.DefaultMetrics);

    // Shape of the provider's widget cache with the default set: 2 days, no hourly forecast (HF is off).
    private static WeatherSnapshot WidgetSnapshot() => new(
        "Asia/Bangkok", 7 * 3600,
        new CurrentConditions(DateTimeOffset.Parse("2026-12-24T17:30:00+07:00"), 18.6, null, 1, null, null, null, null, null, false),
        [
            new DailyForecast(new DateOnly(2026, 12, 24), 20.5, 15.1, 10, null, null),
            new DailyForecast(new DateOnly(2026, 12, 25), 21.0, 14.0, 0, null, null),
        ],
        []);

    private static (JsonFileWeatherCache Detail, JsonFileWeatherCache Widget) Caches(TempDir dir) =>
        (new JsonFileWeatherCache(Path.Combine(dir.Path, "cache-detail")), new JsonFileWeatherCache(Path.Combine(dir.Path, "cache")));

    [Fact]
    public async Task Initial_prefers_the_detail_cache()
    {
        using var dir = new TempDir();
        await DetailParserTests.FetchFixture(dir, T0); // writes cache-detail
        var (detail, widget) = Caches(dir);
        widget.Save("bangkok", WidgetSnapshot(), T0.AddMinutes(3));

        var r = WeatherScreenSource.Initial("bangkok", detail, widget);

        Assert.Equal(Freshness.Stored, r.Freshness);
        Assert.Equal(T0, r.FetchedAt);
        Assert.Equal(10, r.Weather!.Days.Count);
    }

    [Fact]
    public void Initial_falls_back_to_the_widget_cache_without_writing_anything()
    {
        using var dir = new TempDir();
        var (detail, widget) = Caches(dir);
        widget.Save("bangkok", WidgetSnapshot(), T0);
        var before = Directory.GetFiles(dir.Path, "*", SearchOption.AllDirectories).Select(File.ReadAllText).ToList();

        var r = WeatherScreenSource.Initial("bangkok", detail, widget);

        Assert.Equal((Freshness.Stored, (DateTimeOffset?)T0), (r.Freshness, r.FetchedAt));
        Assert.Equal(2, r.Weather!.Days.Count);
        Assert.False(Directory.Exists(Path.Combine(dir.Path, "cache-detail")));
        Assert.Equal(before, Directory.GetFiles(dir.Path, "*", SearchOption.AllDirectories).Select(File.ReadAllText).ToList());
    }

    [Fact]
    public void Initial_without_any_cache_is_no_data()
    {
        using var dir = new TempDir();
        var (detail, widget) = Caches(dir);

        var r = WeatherScreenSource.Initial("bangkok", detail, widget);

        Assert.Equal(Freshness.NoData, r.Freshness);
        Assert.Null(r.Weather);
    }

    [Fact]
    public async Task After_a_successful_fetch_the_fetch_result_is_shown()
    {
        using var dir = new TempDir();
        var fetched = await DetailParserTests.FetchFixture(dir, T0);
        var shown = new PlaceWeatherResult("bangkok", Freshness.Stored, WidgetSnapshot(), T0.AddHours(-2), null);

        Assert.Same(fetched, WeatherScreenSource.AfterFetch(fetched, shown));
    }

    [Fact]
    public void After_a_failed_fetch_with_detail_cache_the_detail_cache_is_shown()
    {
        var fromDetail = new PlaceWeatherResult("bangkok", Freshness.FromCache, WidgetSnapshot(), T0, "boom", RefreshFailure.Network);
        var shown = new PlaceWeatherResult("bangkok", Freshness.Stored, WidgetSnapshot(), T0, null);

        Assert.Same(fromDetail, WeatherScreenSource.AfterFetch(fromDetail, shown));
    }

    [Theory]
    [InlineData(RefreshFailure.Network, ScreenStatus.Offline, "Mất mạng · dữ liệu 17:35")]
    [InlineData(RefreshFailure.InvalidResponse, ScreenStatus.DataError, "Lỗi dữ liệu · dữ liệu 17:35")] // 200 with broken data = Data error
    [InlineData(RefreshFailure.ApiRejected, ScreenStatus.DataError, "Lỗi dữ liệu · dữ liệu 17:35")]
    public void Failed_fetch_without_detail_cache_keeps_the_widget_data_on_screen(RefreshFailure failure, ScreenStatus status, string text)
    {
        var shown = new PlaceWeatherResult("bangkok", Freshness.Stored, WidgetSnapshot(), T0, null);
        var noData = new PlaceWeatherResult("bangkok", Freshness.NoData, null, null, "Cannot parse range", failure);

        var r = WeatherScreenSource.AfterFetch(noData, shown);

        Assert.Equal((Freshness.FromCache, failure, "Cannot parse range"), (r.Freshness, r.Failure, r.Error));
        Assert.Same(shown.Weather, r.Weather);
        Assert.Equal(T0, r.FetchedAt);
        var screen = Screens.Build(r, BangkokConfig, Now, Interval, BangkokMachine);
        Assert.Equal((status, text), (screen.Status, screen.StatusText));
        Assert.Equal("Cannot parse range", screen.ErrorDetail);
        // The content is still there: current block + 2 days of the widget cache; no hours (nothing is made up).
        Assert.Equal("19", screen.Current!.Number);
        Assert.Equal(2, screen.Days.Count);
        Assert.Empty(screen.Hours);
    }

    [Fact]
    public void Failed_fetch_with_nothing_on_screen_stays_no_data_with_the_error()
    {
        var shown = new PlaceWeatherResult("bangkok", Freshness.NoData, null, null, null);
        var noData = new PlaceWeatherResult("bangkok", Freshness.NoData, null, null, "No such host", RefreshFailure.Network);

        var r = WeatherScreenSource.AfterFetch(noData, shown);

        Assert.Same(noData, r);
        var screen = Screens.Build(r, BangkokConfig, Now, Interval, BangkokMachine);
        Assert.Equal((ScreenStatus.NoData, "Chưa có dữ liệu · mất mạng"), (screen.Status, screen.StatusText));
    }

    [Fact]
    public void Repeated_failures_keep_the_original_data_time()
    {
        var shown = new PlaceWeatherResult("bangkok", Freshness.Stored, WidgetSnapshot(), T0, null);
        var fail = new PlaceWeatherResult("bangkok", Freshness.NoData, null, null, "x", RefreshFailure.Network);

        var once = WeatherScreenSource.AfterFetch(fail, shown);
        var twice = WeatherScreenSource.AfterFetch(fail with { Failure = RefreshFailure.ApiRejected, Error = "y" }, once);

        Assert.Equal((T0, RefreshFailure.ApiRejected, "y"), (twice.FetchedAt!.Value, twice.Failure, twice.Error));
        Assert.Same(shown.Weather, twice.Weather);
    }
}
