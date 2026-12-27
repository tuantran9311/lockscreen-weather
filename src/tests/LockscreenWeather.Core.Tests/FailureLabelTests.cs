namespace LockscreenWeather.Core.Tests;

/// <summary>
/// HTTP 200 nhung du lieu hong (InvalidResponse) mang nhan "Lỗi dữ liệu",
/// khong phai "Mất mạng" - cho CA the widget lan man hinh Thoi tiet (1 quy tac dung chung: RefreshFailure.IsDataError).
/// Nut Thu lai chi hien cho loi co the tu het (mang/timeout/5xx); loi du lieu/4xx bam lai van loi ma ton 2,3 luot.
/// </summary>
public class FailureLabelTests
{
    private static readonly DateTimeOffset FetchedAt = DateTimeOffset.Parse("2026-12-22T12:46:00Z");
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(30);
    private static readonly TimeZoneInfo BangkokMachine = TimeZoneInfo.CreateCustomTimeZone("may+7", TimeSpan.FromHours(7), "may+7", "may+7");
    private static readonly Place Bangkok = new("bangkok", 13.754, 100.5014);
    private static readonly PlaceConfig BangkokConfig =
        new("bangkok", "Bangkok", 13.754, 100.5014, "Asia/Bangkok", AppConfig.DefaultMetrics);

    [Theory]
    [InlineData(RefreshFailure.None, false)]
    [InlineData(RefreshFailure.Network, false)]
    [InlineData(RefreshFailure.ApiRejected, true)]
    [InlineData(RefreshFailure.InvalidResponse, true)]
    public void Data_error_rule_covers_4xx_and_unreadable_200(RefreshFailure failure, bool dataError) =>
        Assert.Equal(dataError, failure.IsDataError());

    /// <summary>Lan 1 lay thanh cong (co cache), lan 2 HTTP 200 voi than khong phai JSON -> FromCache/InvalidResponse.</summary>
    private static async Task<PlaceWeatherResult> GarbledAfterGoodAsync()
    {
        using var dir = new TempDir();
        var clock = new FixedTimeProvider(FetchedAt);
        var http = new FakeHttpHandler().RespondWithFixture("forecast-single.json").RespondWithBody("<html>proxy</html>");
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), clock);
        await service.RefreshAsync([Bangkok], TestMetrics.All);
        clock.Now = FetchedAt.AddMinutes(30);
        return (await service.RefreshAsync([Bangkok], TestMetrics.All))[0];
    }

    [Fact]
    public async Task Card_labels_an_unreadable_200_as_data_error_not_offline()
    {
        var result = await GarbledAfterGoodAsync();
        Assert.Equal((Freshness.FromCache, RefreshFailure.InvalidResponse), (result.Freshness, result.Failure));
        var now = FetchedAt.AddMinutes(30);

        var vi = CardFormatter.Format(result, new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese, TestMetrics.All), now, Interval);
        var en = CardFormatter.Format(result, new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.English, TestMetrics.All), now, Interval);

        Assert.Equal(CardState.DataError, vi.State);
        Assert.Equal("Lỗi dữ liệu · dữ liệu 19:46", vi.FreshnessText);
        Assert.Equal("Data error · data 19:46", en.FreshnessText);
        Assert.Equal("16°C", vi.Temperature); // van giu so lieu cache
    }

    [Fact]
    public async Task Card_JSON_for_an_unreadable_200_is_the_data_error_card()
    {
        var settings = new CardSettings("Tokyo", TemperatureUnit.Celsius, UiLanguage.Vietnamese, TestMetrics.All);
        var garbled = CardFormatter.Format(await GarbledAfterGoodAsync(), settings, FetchedAt.AddMinutes(30), Interval);

        // Cung mau canh bao Attention nhu moi loi; chi khac chu nhan.
        string json = WidgetCard.ToAdaptiveCardJson(garbled);
        Assert.Contains("Lỗi dữ liệu · dữ liệu 19:46", json);
        Assert.DoesNotContain("Mất mạng", json);
        Assert.Contains("\"color\":\"Attention\"", json);
    }

    [Theory]
    [InlineData(RefreshFailure.None)]
    [InlineData(RefreshFailure.Network)]
    [InlineData(RefreshFailure.ApiRejected)]
    [InlineData(RefreshFailure.InvalidResponse)]
    public async Task Card_and_weather_screen_agree_on_the_failure_label(RefreshFailure failure)
    {
        using var dir = new TempDir();
        var fresh = await DetailParserTests.FetchFixture(dir, FetchedAt);
        var failed = fresh with { Freshness = Freshness.FromCache, Failure = failure, Error = "x" };
        var now = FetchedAt.AddMinutes(5);

        var card = CardFormatter.Format(failed, new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese, TestMetrics.All), now, Interval);
        var screen = Screens.Build(failed, BangkokConfig, now, Interval, BangkokMachine);

        Assert.Equal(card.State == CardState.DataError, screen.Status == ScreenStatus.DataError);
        Assert.Equal(card.State == CardState.Offline, screen.Status == ScreenStatus.Offline);
        Assert.Equal(failure.IsDataError(), screen.Status == ScreenStatus.DataError);
    }

    // ---- Nut Thu lai ----

    [Theory]
    [InlineData(RefreshFailure.Network, true)]          // mang/timeout/5xx: co the tu het -> cho thu lai
    [InlineData(RefreshFailure.ApiRejected, false)]     // 4xx: request sai, bam lai van loi ma ton 2,3 luot
    [InlineData(RefreshFailure.InvalidResponse, false)] // 200 du lieu hong: cung xac dinh nhu 4xx
    public async Task Retry_is_offered_only_when_retrying_can_help_with_cached_data(RefreshFailure failure, bool canRetry)
    {
        using var dir = new TempDir();
        var fresh = await DetailParserTests.FetchFixture(dir, FetchedAt);
        var failed = fresh with { Freshness = Freshness.FromCache, Failure = failure, Error = "x" };

        Assert.Equal(canRetry, Screens.Build(failed, BangkokConfig, FetchedAt.AddMinutes(5), Interval, BangkokMachine).CanRetry);
    }

    [Theory]
    [InlineData(RefreshFailure.None, true)] // chua lay lan nao (vd. lan lay bi huy) -> van cho lay
    [InlineData(RefreshFailure.Network, true)]
    [InlineData(RefreshFailure.ApiRejected, false)]
    [InlineData(RefreshFailure.InvalidResponse, false)]
    public void Retry_is_offered_only_when_retrying_can_help_without_data(RefreshFailure failure, bool canRetry)
    {
        var none = new PlaceWeatherResult("bangkok", Freshness.NoData, null, null, "x", failure);

        Assert.Equal(canRetry, Screens.Build(none, BangkokConfig, FetchedAt, Interval, BangkokMachine).CanRetry);
    }

    [Fact]
    public async Task Fresh_and_stale_data_offer_no_retry()
    {
        using var dir = new TempDir();
        var fresh = await DetailParserTests.FetchFixture(dir, FetchedAt);

        var ok = Screens.Build(fresh, BangkokConfig, FetchedAt.AddMinutes(5), Interval, BangkokMachine);
        var stale = Screens.Build(fresh, BangkokConfig, FetchedAt.AddHours(2), Interval, BangkokMachine);

        Assert.Equal((ScreenStatus.Fresh, false), (ok.Status, ok.CanRetry));
        Assert.Equal((ScreenStatus.Stale, false), (stale.Status, stale.CanRetry));
    }
}
