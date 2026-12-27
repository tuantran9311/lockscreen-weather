namespace LockscreenWeather.Core.Tests;

// the user sets the priority order of the details; the first 2 are shown, the following ones are reported as "no room", not dropped silently.
public class DetailPriorityTests
{
    private static readonly DateTimeOffset FetchedAt = DateTimeOffset.Parse("2026-12-22T12:46:00Z");
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(30);

    private static async Task<PlaceWeatherResult> BangkokAsync()
    {
        using var dir = new TempDir();
        var http = new FakeHttpHandler().RespondWithFixture("forecast-single.json");
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(FetchedAt));
        return (await service.RefreshAsync([new Place("bangkok", 13.754, 100.5014)], TestMetrics.All))[0];
    }

    [Fact]
    public async Task Details_follow_the_users_priority_order_not_a_fixed_order()
    {
        var settings = new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese,
            [Metric.Temperature, Metric.PrecipitationChance, Metric.Humidity, Metric.HighLow, Metric.UpdatedAt]);

        var card = CardFormatter.Format(await BangkokAsync(), settings, FetchedAt.AddMinutes(5), Interval);

        Assert.Equal(["Mưa 0%", "Độ ẩm 80%"], card.Details);
        Assert.Equal(1, card.OmittedDetails);
    }

    [Fact]
    public void Plan_marks_the_first_two_small_card_details_as_shown_and_the_rest_as_not_fitting()
    {
        var plan = CardFormatter.PlanDetails(
            [Metric.Temperature, Metric.Condition, Metric.Wind, Metric.HighLow, Metric.UvIndex, Metric.UpdatedAt, Metric.SunriseSunset]);

        Assert.Equal([Metric.Wind, Metric.HighLow], plan.Shown);
        Assert.Equal([Metric.UvIndex, Metric.SunriseSunset], plan.NotFitting);
    }

    [Fact]
    public void Plan_ignores_main_row_items_and_counts_forecasts_as_never_fitting_small()
    {
        var plan = CardFormatter.PlanDetails([Metric.HourlyForecast, Metric.Pressure]);

        Assert.Equal([Metric.Pressure], plan.Shown);
        Assert.Equal([Metric.HourlyForecast], plan.NotFitting);
    }

    [Fact]
    public void Slot_without_a_place_still_gets_a_card_with_guidance()
    {
        var vi = CardFormatter.NoPlaceForSlot(UiLanguage.Vietnamese);
        var en = CardFormatter.NoPlaceForSlot(UiLanguage.English);

        Assert.Equal(CardState.NoData, vi.State);
        Assert.Equal("Chưa có địa điểm cho ô này — thêm trong app", vi.FreshnessText);
        Assert.Equal("No place for this slot yet — add one in the app", en.FreshnessText);
    }
}

// estimate of calls/day from the config (Open-Meteo counts a request with > 10 variables as several calls, fractionally).
public class QuotaEstimateTests
{
    private static AppConfig Config(int places, IReadOnlyList<Metric> metrics, int minutes = 30) =>
        new(AppConfig.CurrentSchemaVersion,
            Enumerable.Range(0, places).Select(i => new PlaceConfig($"p{i}", $"P{i}", i, i, null, metrics)).ToList(),
            TimeSpan.FromMinutes(minutes));

    [Fact]
    public void Spec_default_set_with_four_places_is_192_calls_per_day()
    {
        var q = QuotaEstimate.For(Config(4, AppConfig.DefaultMetrics));

        Assert.Equal(6, q.Variables);
        Assert.Equal(1.0, q.CallsPerRequest);
        Assert.Equal(192, q.CallsPerDay);
        Assert.False(q.AboveSafeBudget);
    }

    [Fact]
    public void Every_small_card_metric_with_four_places_is_about_269_calls_per_day()
    {
        Metric[] all = [Metric.Temperature, Metric.Condition, Metric.FeelsLike, Metric.HighLow, Metric.Humidity, Metric.Wind,
            Metric.Pressure, Metric.UvIndex, Metric.PrecipitationChance, Metric.SunriseSunset, Metric.UpdatedAt];

        var q = QuotaEstimate.For(Config(4, all));

        Assert.Equal(14, q.Variables);
        Assert.Equal(1.4, q.CallsPerRequest, 3);
        Assert.Equal(269, q.CallsPerDay);
        Assert.True(q.AboveSafeBudget);
    }

    [Fact]
    public void Longer_interval_and_fewer_places_lower_the_estimate()
    {
        Assert.Equal(24, QuotaEstimate.For(Config(1, AppConfig.DefaultMetrics, minutes: 60)).CallsPerDay);
        Assert.Equal(0, QuotaEstimate.For(Config(0, AppConfig.DefaultMetrics)).CallsPerDay);
    }
}
