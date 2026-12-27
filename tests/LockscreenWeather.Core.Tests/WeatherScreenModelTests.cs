namespace LockscreenWeather.Core.Tests;

// formatted texts for the Weather screen, built from the REAL fixture forecast-detail.json
// Every expected value is computed by hand from the fixture.
public class WeatherScreenModelTests
{
    private static readonly DateTimeOffset FetchedAt = DateTimeOffset.Parse("2026-12-24T10:35:00Z"); // 17:35 Bangkok
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-24T17:40:00+07:00");
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(30);
    private static readonly TimeZoneInfo BangkokMachine = TimeZoneInfo.CreateCustomTimeZone("may+7", TimeSpan.FromHours(7), "may+7", "may+7");
    private static readonly TimeZoneInfo TokyoMachine = TimeZoneInfo.CreateCustomTimeZone("may+9", TimeSpan.FromHours(9), "may+9", "may+9");

    private static PlaceConfig Place(TemperatureUnit unit = TemperatureUnit.Celsius) =>
        new("bangkok", "Bangkok", 13.754, 100.5014, "Asia/Bangkok", AppConfig.DefaultMetrics, unit);

    private static async Task<PlaceWeatherResult> Fresh()
    {
        using var dir = new TempDir();
        return await DetailParserTests.FetchFixture(dir, FetchedAt);
    }

    private static async Task<WeatherScreen> Screen(DateTimeOffset? now = null, TemperatureUnit unit = TemperatureUnit.Celsius, TimeZoneInfo? machine = null) =>
        Screens.Build(await Fresh(), Place(unit), now ?? Now, Interval, machine ?? BangkokMachine);

    [Fact]
    public async Task Current_block_shows_big_number_unit_condition_and_feels_like_high_low()
    {
        var s = await Screen();

        Assert.Equal(ScreenStatus.Fresh, s.Status);
        Assert.Null(s.StatusText);
        Assert.Equal("Cập nhật 17:35", s.UpdatedText);
        var c = s.Current!;
        Assert.Equal(("19", "°C", "Gần như quang", 1, (bool?)false), (c.Number, c.Unit, c.Condition, c.WeatherCode, c.IsDay));
        // 20.6 -> 21; high 20.5 -> 21 (rounded away from 0); low 15.1 -> 15.
        Assert.Equal("Cảm nhận 21° · Cao 21° · Thấp 15°", c.Summary);
    }

    [Fact]
    public async Task Fahrenheit_place_converts_every_temperature()
    {
        var s = await Screen(unit: TemperatureUnit.Fahrenheit);

        Assert.Equal(("67", "°F"), (s.Current!.Number, s.Current.Unit)); // 19.3 °C = 66.74 °F
        Assert.Equal("68°", s.Hours[0].Temperature);                        // 19.8 °C = 67.64 °F
        Assert.Equal(("59°", "69°"), (s.Days[0].Low, s.Days[0].High));      // 15.1 -> 59.18; 20.5 -> 68.9
        Assert.Equal("61°", s.Chips.Single(ch => ch.Label == "Điểm sương").Value); // 15.9 -> 60.62
    }

    [Fact]
    public async Task Chips_follow_the_fixed_order_with_units_and_vietnamese_compass()
    {
        var s = await Screen();

        Assert.Equal(
        [
            new ScreenChip("Độ ẩm", "81%"),
            new ScreenChip("Gió", "5 km/h ĐB (giật 9)"),   // 64° -> northeast; gusts 9.4 -> 9
            new ScreenChip("Áp suất", "1018 hPa"),
            new ScreenChip("UV", "0 (max 5)"),             // current 0; max of the day 4.8 -> 5
            new ScreenChip("Điểm sương", "16°"),
            new ScreenChip("Tầm nhìn", "13 km"),
            new ScreenChip("Mưa hôm nay", "4%"),
        ], s.Chips);
    }

    [Fact]
    public async Task Chip_without_data_is_hidden_and_others_stay()
    {
        var fresh = await Fresh();
        var c = fresh.Weather!.Current with { RelativeHumidity = null, VisibilityMeters = null, WindGustsKmh = null, WindDirectionDegrees = null };
        var result = fresh with { Weather = fresh.Weather with { Current = c } };

        var s = Screens.Build(result, Place(), Now, Interval, BangkokMachine);

        Assert.DoesNotContain(s.Chips, ch => ch.Label is "Độ ẩm" or "Tầm nhìn");
        Assert.Equal("5 km/h", s.Chips.Single(ch => ch.Label == "Gió").Value);
        Assert.Equal(5, s.Chips.Count);
    }

    [Theory]
    [InlineData(4500, "4,5 km")]
    [InlineData(10000, "10 km")]
    [InlineData(800, "800 m")]
    [InlineData(950, "950 m")]
    [InlineData(999.6, "1 km")]
    [InlineData(9960, "10 km")]
    [InlineData(1000, "1 km")]
    public async Task Visibility_is_shown_in_km_or_m(double meters, string expected)
    {
        var fresh = await Fresh();
        var result = fresh with { Weather = fresh.Weather! with { Current = fresh.Weather.Current with { VisibilityMeters = meters } } };

        var s = Screens.Build(result, Place(), Now, Interval, BangkokMachine);

        Assert.Equal(expected, s.Chips.Single(ch => ch.Label == "Tầm nhìn").Value);
    }

    [Fact]
    public async Task Hourly_strip_starts_at_the_running_hour_labelled_now_in_place_time()
    {
        var s = await Screen();

        Assert.Equal(24, s.Hours.Count);
        Assert.Equal(new ScreenHour("Bây giờ", "20°", "0%", 2, true), s.Hours[0]);   // 17:00, 19.8 -> 20
        Assert.Equal(new ScreenHour("18:00", "19°", "0%", 1, false), s.Hours[1]);
        Assert.Equal(("04:00", "37%", 51), (s.Hours[11].Label, s.Hours[11].Rain, s.Hours[11].WeatherCode));
        Assert.Equal("16:00", s.Hours[^1].Label);
    }

    [Fact]
    public async Task Old_data_gives_fewer_hours_instead_of_inventing_them()
    {
        var s = await Screen(now: DateTimeOffset.Parse("2026-12-25T03:10:00+07:00"));

        Assert.Equal(14, s.Hours.Count); // 03:00 .. 16:00
        Assert.Equal("Bây giờ", s.Hours[0].Label);
        Assert.Equal("04:00", s.Hours[1].Label);
    }

    [Fact]
    public async Task Daily_list_has_ten_rows_from_today_with_weekday_labels_and_range_bars()
    {
        var s = await Screen();

        Assert.Equal(10, s.Days.Count);
        Assert.Equal(["Hôm nay", "T6 25/12", "T7 26/12", "CN 27/12", "T2 28/12"], s.Days.Take(5).Select(d => d.Label));
        Assert.Equal(("15°", "21°", "4%", 3), (s.Days[0].Low, s.Days[0].High, s.Days[0].Rain, s.Days[0].WeatherCode));
        // Range bar: min of all days 8.2, max 22.4 (30 December).
        Assert.Equal((15.1 - 8.2) / 14.2, s.Days[0].BarStart!.Value, 6);
        Assert.Equal((20.5 - 8.2) / 14.2, s.Days[0].BarEnd!.Value, 6);
        Assert.Equal(0.0, s.Days[4].BarStart!.Value, 6);
        Assert.Equal(1.0, s.Days[6].BarEnd!.Value, 6);
    }

    [Fact]
    public async Task Sun_section_gives_rise_set_and_day_length()
    {
        var s = await Screen();

        // 06:30:xx -> 17:21:xx = 39080 s = 10 hours 51 minutes.
        Assert.Equal(new ScreenSun("06:30", "17:21", "10 giờ 51 phút"), s.Sun);
    }

    [Fact]
    public async Task Zone_note_appears_only_when_the_machine_is_in_another_time_zone()
    {
        Assert.Null((await Screen(machine: BangkokMachine)).ZoneNote);
        Assert.Equal("giờ Bangkok", (await Screen(machine: TokyoMachine)).ZoneNote);
    }

    [Fact]
    public async Task Data_older_than_two_intervals_is_stale()
    {
        var s = await Screen(now: FetchedAt.AddMinutes(61));

        Assert.Equal(ScreenStatus.Stale, s.Status);
        Assert.Equal("Dữ liệu cũ · 17:35", s.StatusText);
        Assert.NotNull(s.Current); // still shows the numbers
    }

    [Theory]
    [InlineData(RefreshFailure.Network, ScreenStatus.Offline, "Mất mạng · dữ liệu 17:35")]
    [InlineData(RefreshFailure.InvalidResponse, ScreenStatus.DataError, "Lỗi dữ liệu · dữ liệu 17:35")] // 200 with broken data = Data error
    [InlineData(RefreshFailure.ApiRejected, ScreenStatus.DataError, "Lỗi dữ liệu · dữ liệu 17:35")]
    public async Task Failed_refresh_keeps_cached_numbers_with_a_labelled_status(RefreshFailure failure, ScreenStatus status, string text)
    {
        var fresh = await Fresh();
        var cached = fresh with { Freshness = Freshness.FromCache, Failure = failure, Error = "Open-Meteo 400: Cannot initialize" };

        var s = Screens.Build(cached, Place(), Now, Interval, BangkokMachine);

        Assert.Equal((status, text), (s.Status, s.StatusText));
        Assert.Equal("Open-Meteo 400: Cannot initialize", s.ErrorDetail);
        Assert.Equal("19", s.Current!.Number);
        Assert.Equal(24, s.Hours.Count);
    }

    [Fact]
    public async Task Cache_from_days_ago_hides_today_items_instead_of_showing_another_day()
    {
        // App opened while offline, detail cache from 3 days ago, but does the 10-day forecast still contain "today"?
        // The day 2027-01-03 is OUTSIDE the 10 days of the fixture -> the numbers of 2 January must not be shown as "today".
        var fresh = await Fresh();
        var old = fresh with { Freshness = Freshness.FromCache, Failure = RefreshFailure.Network };

        var s = Screens.Build(old, Place(), DateTimeOffset.Parse("2027-01-03T09:00:00+07:00"), Interval, BangkokMachine);

        Assert.Equal("Cảm nhận 21°", s.Current!.Summary);            // no High/Low of another day
        Assert.Equal("0", s.Chips.Single(ch => ch.Label == "UV").Value); // no max of another day
        Assert.DoesNotContain(s.Chips, ch => ch.Label == "Mưa hôm nay");
        Assert.Null(s.Sun);
        Assert.Empty(s.Days);
        Assert.Empty(s.Hours);
        Assert.Equal(ScreenStatus.Offline, s.Status);
    }

    [Theory]
    [InlineData(RefreshFailure.Network, "Chưa có dữ liệu · mất mạng")]
    [InlineData(RefreshFailure.InvalidResponse, "Chưa có dữ liệu · lỗi dữ liệu")]
    [InlineData(RefreshFailure.ApiRejected, "Chưa có dữ liệu · lỗi dữ liệu")]
    [InlineData(RefreshFailure.None, "Chưa có dữ liệu")]
    public void No_data_still_separates_offline_from_data_error(RefreshFailure failure, string text)
    {
        var none = new PlaceWeatherResult("bangkok", Freshness.NoData, null, null, "x", failure);

        Assert.Equal(text, Screens.Build(none, Place(), Now, Interval, BangkokMachine).StatusText);
    }

    [Fact]
    public void No_data_at_all_still_explains_itself()
    {
        var none = new PlaceWeatherResult("bangkok", Freshness.NoData, null, null, "No such host is known.", RefreshFailure.Network);

        var s = Screens.Build(none, Place(), Now, Interval, BangkokMachine);

        Assert.Equal((ScreenStatus.NoData, "Chưa có dữ liệu · mất mạng", "No such host is known."), (s.Status, s.StatusText, s.ErrorDetail));
        Assert.Equal("Bangkok", s.PlaceName);
        Assert.Null(s.Current);
        Assert.Empty(s.Chips);
        Assert.Empty(s.Hours);
        Assert.Empty(s.Days);
    }

    [Fact]
    public async Task Widget_cache_without_detail_fields_still_builds_the_current_block()
    {
        // The "show at once" step: the app reads the widget cache (few variables) before detail data is available.
        using var dir = new TempDir();
        var widgetCache = new JsonFileWeatherCache(dir.Path);
        await new WeatherService(new HttpClient(new FakeHttpHandler().RespondWithFixture("forecast-default-metrics.json")), widgetCache,
            new FixedTimeProvider(DateTimeOffset.Parse("2026-12-22T13:32:03Z"))).RefreshAsync([new Place("tokyo", 35.6895, 139.6917)], TestMetrics.SpecDefaults);
        var stored = PlaceWeatherResult.FromStoredCache("tokyo", widgetCache);
        var tokyo = new PlaceConfig("tokyo", "Tokyo", 35.6895, 139.6917, "Asia/Tokyo", AppConfig.DefaultMetrics);

        var s = Screens.Build(stored, tokyo, DateTimeOffset.Parse("2026-12-22T13:40:00Z"), Interval, TokyoMachine);

        Assert.Equal(ScreenStatus.Fresh, s.Status);
        Assert.NotNull(s.Current);
        Assert.Empty(s.Hours);
        Assert.DoesNotContain(s.Chips, ch => ch.Label is "Độ ẩm" or "Tầm nhìn" or "Gió");
    }
}
