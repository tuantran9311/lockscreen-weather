namespace LockscreenWeather.Core.Tests;

// all texts of the Weather screen are in Core and tested; the UI only assigns them.
public class WeatherScreenTextTests
{
    private static readonly DateTimeOffset FetchedAt = DateTimeOffset.Parse("2026-12-24T10:35:00Z"); // 17:35 Bangkok
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-24T17:40:00+07:00");
    private static readonly TimeZoneInfo BangkokMachine = TimeZoneInfo.CreateCustomTimeZone("may+7", TimeSpan.FromHours(7), "may+7", "may+7");
    private static readonly TimeZoneInfo TokyoMachine = TimeZoneInfo.CreateCustomTimeZone("may+9", TimeSpan.FromHours(9), "may+9", "may+9");
    private static readonly PlaceConfig Bangkok = new("bangkok", "Bangkok", 13.754, 100.5014, "Asia/Bangkok", AppConfig.DefaultMetrics);

    private static async Task<WeatherScreen> Screen(TimeZoneInfo machine)
    {
        using var dir = new TempDir();
        var r = await DetailParserTests.FetchFixture(dir, FetchedAt);
        return Screens.Build(r, Bangkok, Now, TimeSpan.FromMinutes(30), machine);
    }

    private static WeatherScreen NoData() =>
        Screens.Build(new PlaceWeatherResult("bangkok", Freshness.NoData, null, null, null), Bangkok, Now, TimeSpan.FromMinutes(30), BangkokMachine);

    [Fact]
    public async Task Updated_line_adds_the_zone_note_only_when_zones_differ()
    {
        Assert.Equal("Cập nhật 17:35", WeatherScreenText.UpdatedLine(await Screen(BangkokMachine), loading: false));
        Assert.Equal("Cập nhật 17:35 (giờ Bangkok)", WeatherScreenText.UpdatedLine(await Screen(TokyoMachine), loading: true));
    }

    [Fact]
    public void Updated_line_without_data_says_loading_only_while_loading()
    {
        Assert.Equal("Đang tải…", WeatherScreenText.UpdatedLine(NoData(), loading: true));
        Assert.Equal("", WeatherScreenText.UpdatedLine(NoData(), loading: false));
    }

    [Fact]
    public void No_data_frame_text()
    {
        Assert.Equal("Đang tải…", WeatherScreenText.NoDataLine(NoData(), loading: true));
        Assert.Equal("Chưa có dữ liệu", WeatherScreenText.NoDataLine(NoData(), loading: false));
        var offline = Screens.Build(new PlaceWeatherResult("bangkok", Freshness.NoData, null, null, "x", RefreshFailure.Network),
            Bangkok, Now, TimeSpan.FromMinutes(30), BangkokMachine);
        Assert.Equal("Chưa có dữ liệu · mất mạng", WeatherScreenText.NoDataLine(offline, loading: false));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("40%", "💧40%")]
    public void Rain_gets_a_drop_prefix(string? rain, string expected) =>
        Assert.Equal(expected, WeatherScreenText.Rain(rain));

    [Fact]
    public void Missing_value_is_a_dash()
    {
        Assert.Equal("—", WeatherScreenText.OrDash(null));
        Assert.Equal("7°", WeatherScreenText.OrDash("7°"));
    }

    [Fact]
    public void Sun_line() =>
        Assert.Equal("Mọc 06:35 · Lặn 17:24 · Ngày dài 10 giờ 49 phút",
            WeatherScreenText.SunLine(UiLanguage.Vietnamese, new ScreenSun("06:35", "17:24", "10 giờ 49 phút")));

    [Theory]
    [InlineData(0, "10 ngày tới")]
    [InlineData(2, "2 ngày tới")]
    [InlineData(10, "10 ngày tới")]
    public void Days_header_counts_only_when_fewer_than_10(int count, string expected) =>
        Assert.Equal(expected, WeatherScreenText.DaysHeader(UiLanguage.Vietnamese, count));

    [Fact]
    public void Manual_refresh_lock_note_names_the_lock() =>
        Assert.Equal("Vừa làm mới — mỗi địa điểm cách nhau ít nhất 60 giây.", WeatherScreenText.ManualRefreshLocked(UiLanguage.Vietnamese));

    [Fact]
    public async Task Only_the_first_day_is_marked_today()
    {
        var s = await Screen(BangkokMachine);
        Assert.Equal([true, false, false], s.Days.Take(3).Select(d => d.IsToday));
    }
}
