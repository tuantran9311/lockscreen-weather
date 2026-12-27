namespace LockscreenWeather.Core.Tests;

// calls of the app are counted per day (soft limit 100/day, warns only).
public class DailyCallCounterTests
{
    private static readonly TimeZoneInfo Plus9 = TimeZoneInfo.CreateCustomTimeZone("may+9", TimeSpan.FromHours(9), "may+9", "may+9");

    [Fact]
    public void Calls_accumulate_within_the_same_local_day()
    {
        using var dir = new TempDir();
        var clock = new FixedTimeProvider(DateTimeOffset.Parse("2026-12-24T09:00:00+09:00"));
        var counter = new DailyCallCounter(Path.Combine(dir.Path, "app-calls.json"), clock, Plus9);

        Assert.Equal(0, counter.Today());
        Assert.Equal(2.3, counter.Add(2.3));
        Assert.Equal(4.6, counter.Add(2.3));
        Assert.Equal(4.6, new DailyCallCounter(Path.Combine(dir.Path, "app-calls.json"), clock, Plus9).Today());
    }

    [Fact]
    public void A_new_local_day_starts_from_zero()
    {
        using var dir = new TempDir();
        string path = Path.Combine(dir.Path, "app-calls.json");
        var clock = new FixedTimeProvider(DateTimeOffset.Parse("2026-12-24T23:59:00+09:00"));
        var counter = new DailyCallCounter(path, clock, Plus9);
        counter.Add(9.2);

        clock.Now = DateTimeOffset.Parse("2026-12-25T00:01:00+09:00");

        Assert.Equal(0, counter.Today());
        Assert.Equal(2.3, counter.Add(2.3));
    }

    [Theory]
    [InlineData("khong phai json")]
    [InlineData("""{ "date": "2026-12-24", "calls": "nhieu" }""")]
    [InlineData("""{ "date": "2026-12-24", "calls": -5 }""")]
    [InlineData("[]")]
    [InlineData("")]
    public void Broken_file_counts_as_zero_without_throwing(string content)
    {
        using var dir = new TempDir();
        string path = Path.Combine(dir.Path, "app-calls.json");
        File.WriteAllText(path, content);
        var counter = new DailyCallCounter(path, new FixedTimeProvider(DateTimeOffset.Parse("2026-12-24T12:00:00+09:00")), Plus9);

        Assert.Equal(0, counter.Today());
        Assert.Equal(2.3, counter.Add(2.3));
    }

    [Fact]
    public void Missing_file_and_folder_count_as_zero()
    {
        using var dir = new TempDir();
        var counter = new DailyCallCounter(Path.Combine(dir.Path, "chua-co", "app-calls.json"),
            new FixedTimeProvider(DateTimeOffset.Parse("2026-12-24T12:00:00+09:00")), Plus9);

        Assert.Equal(0, counter.Today());
        Assert.Equal(1, counter.Add(1));
    }

    [Fact]
    public void Soft_budget_warns_only_above_100_and_never_blocks()
    {
        using var dir = new TempDir();
        var counter = new DailyCallCounter(Path.Combine(dir.Path, "app-calls.json"),
            new FixedTimeProvider(DateTimeOffset.Parse("2026-12-24T12:00:00+09:00")), Plus9);

        counter.Add(100);
        Assert.False(counter.AboveSoftBudget);
        Assert.Equal(102.3, counter.Add(2.3)); // still counts, does not block
        Assert.True(counter.AboveSoftBudget);
    }
}

public class AppQuotaTests
{
    [Fact]
    public void Detail_set_is_23_variables_so_one_request_counts_as_2_3_calls()
    {
        Assert.Equal(12, OpenMeteoVariables.Detail.Current.Count);
        Assert.Equal(4, OpenMeteoVariables.Detail.Hourly.Count);
        Assert.Equal(7, OpenMeteoVariables.Detail.Daily.Count);
        Assert.Equal(23, OpenMeteoVariables.Detail.Count);
        Assert.Equal(2.3, AppQuota.CallsPerDetailRequest, 10);
        Assert.Equal(100, AppQuota.SoftBudgetPerDay);
    }

    [Fact]
    public void Widget_budget_is_untouched_by_the_app_detail_set()
    {
        // The provider still requests variables by the metrics that are on (192 calls/day with the default set, 4 places)
        var places = Enumerable.Range(0, 4).Select(i => new PlaceConfig($"p{i}", $"P{i}", i, i, null, AppConfig.DefaultMetrics)).ToList();
        var q = QuotaEstimate.For(new AppConfig(2, places, TimeSpan.FromMinutes(30)));

        Assert.Equal(192, q.CallsPerDay);
        Assert.Equal(QuotaEstimate.SafeBudgetPerDay, 240);
    }

    [Fact]
    public void Every_icon_png_can_be_read_as_bytes_for_the_app()
    {
        foreach (var name in WeatherIcons.AllImages)
        {
            byte[] png = WeatherIcons.PngBytes(name);
            Assert.True(png.Length > 100, name);
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png[..4]);
        }
        Assert.Throws<ArgumentException>(() => WeatherIcons.PngBytes("khong_co"));
    }
}
