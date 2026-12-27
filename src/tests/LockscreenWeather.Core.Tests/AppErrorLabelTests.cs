namespace LockscreenWeather.Core.Tests;

/// <summary>
/// Sua nho sau loi bat ngo cua chinh app (ngoai le noi bo, khong phai loi
/// mang/du lieu) mang nhan rieng "Lỗi app" va CO nut Thu lai. Cung quy tac trang thai dung chung (RefreshFailure.Classify)
/// cho the widget va man hinh Thoi tiet.
/// </summary>
public class AppErrorLabelTests
{
    private static readonly DateTimeOffset FetchedAt = DateTimeOffset.Parse("2026-12-22T12:46:00Z");
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(30);
    private static readonly TimeZoneInfo BangkokMachine = TimeZoneInfo.CreateCustomTimeZone("may+7", TimeSpan.FromHours(7), "may+7", "may+7");
    private static readonly PlaceConfig BangkokConfig =
        new("bangkok", "Bangkok", 13.754, 100.5014, "Asia/Bangkok", AppConfig.DefaultMetrics);

    [Theory]
    [InlineData(RefreshFailure.None, FailureClass.Offline)]
    [InlineData(RefreshFailure.Network, FailureClass.Offline)]
    [InlineData(RefreshFailure.ApiRejected, FailureClass.DataError)]
    [InlineData(RefreshFailure.InvalidResponse, FailureClass.DataError)]
    [InlineData(RefreshFailure.AppError, FailureClass.AppError)]
    public void Shared_rule_classifies_every_failure(RefreshFailure failure, FailureClass expected)
    {
        Assert.Equal(expected, failure.Classify());
        Assert.Equal(expected == FailureClass.DataError, failure.IsDataError());
    }

    private static async Task<PlaceWeatherResult> CachedWithAppError()
    {
        using var dir = new TempDir();
        var fresh = await DetailParserTests.FetchFixture(dir, FetchedAt);
        return fresh with { Freshness = Freshness.FromCache, Failure = RefreshFailure.AppError, Error = "NullReferenceException" };
    }

    [Fact]
    public async Task Weather_screen_labels_an_app_error_and_offers_retry_keeping_the_numbers()
    {
        var s = Screens.Build(await CachedWithAppError(), BangkokConfig, FetchedAt.AddMinutes(5), Interval, BangkokMachine);

        Assert.Equal((ScreenStatus.AppError, "Lỗi app · dữ liệu 19:46"), (s.Status, s.StatusText));
        Assert.Equal("NullReferenceException", s.ErrorDetail);
        Assert.True(s.CanRetry);
        Assert.NotNull(s.Current); // khong xoa trang
        Assert.Equal(24, s.Hours.Count);
    }

    [Fact]
    public void Weather_screen_without_data_names_the_app_error_and_offers_retry()
    {
        var none = new PlaceWeatherResult("bangkok", Freshness.NoData, null, null, "boom", RefreshFailure.AppError);

        var s = Screens.Build(none, BangkokConfig, FetchedAt, Interval, BangkokMachine);

        Assert.Equal((ScreenStatus.NoData, "Chưa có dữ liệu · lỗi app"), (s.Status, s.StatusText));
        Assert.True(s.CanRetry);
    }

    [Fact]
    public async Task App_error_on_a_widget_cache_only_screen_keeps_the_widget_data()
    {
        // Nhanh "chi co cache widget": loi app khi lay chi tiet khong duoc xoa trang noi dung dang hien.
        using var dir = new TempDir();
        var shown = await DetailParserTests.FetchFixture(dir, FetchedAt) with { Freshness = Freshness.Stored };
        var fail = new PlaceWeatherResult("bangkok", Freshness.NoData, null, null, "boom", RefreshFailure.AppError);

        var r = WeatherScreenSource.AfterFetch(fail, shown);

        Assert.Equal((Freshness.FromCache, RefreshFailure.AppError), (r.Freshness, r.Failure));
        Assert.Same(shown.Weather, r.Weather);
        Assert.Equal(ScreenStatus.AppError, Screens.Build(r, BangkokConfig, FetchedAt.AddMinutes(5), Interval, BangkokMachine).Status);
    }

    [Fact]
    public async Task Card_labels_an_app_error_in_both_languages_with_the_alert_color()
    {
        var result = await CachedWithAppError();
        var now = FetchedAt.AddMinutes(5);

        var vi = CardFormatter.Format(result, new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese, TestMetrics.All), now, Interval);
        var en = CardFormatter.Format(result, new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.English, TestMetrics.All), now, Interval);

        Assert.Equal(CardState.AppError, vi.State);
        Assert.Equal("Lỗi app · dữ liệu 19:46", vi.FreshnessText);
        Assert.Equal("App error · data 19:46", en.FreshnessText);
        string json = WidgetCard.ToAdaptiveCardJson(vi);
        Assert.Contains("Lỗi app · dữ liệu 19:46", json);
        Assert.Contains("\"color\":\"Attention\"", json);
    }

    [Fact]
    public async Task Card_and_weather_screen_agree_on_the_app_error_label()
    {
        var result = await CachedWithAppError();
        var now = FetchedAt.AddMinutes(5);

        var card = CardFormatter.Format(result, new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese, TestMetrics.All), now, Interval);
        var screen = Screens.Build(result, BangkokConfig, now, Interval, BangkokMachine);

        Assert.Equal((CardState.AppError, ScreenStatus.AppError), (card.State, screen.Status));
        Assert.Equal(card.FreshnessText, screen.StatusText);
    }
}
