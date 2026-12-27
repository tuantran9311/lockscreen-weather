namespace LockscreenWeather.Core.Tests;

// Seam 3: CardFormatter.Format -> fields of the small card. The input data comes from real fixtures.
public class CardFormatterTests
{
    // 12:46Z = 19:46 in Bangkok (+07:00) = 07:46 in New York (-05:00).
    private static readonly DateTimeOffset FetchedAt = DateTimeOffset.Parse("2026-12-22T12:46:00Z");
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(30);

    private static readonly Metric[] SpecDefaults =
        [Metric.Temperature, Metric.Condition, Metric.HighLow, Metric.PrecipitationChance, Metric.UpdatedAt];

    private static async Task<IReadOnlyList<PlaceWeatherResult>> FreshResultsAsync(string fixture, params Place[] places)
    {
        using var dir = new TempDir();
        var http = new FakeHttpHandler().RespondWithFixture(fixture);
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(FetchedAt));
        return await service.RefreshAsync(places, TestMetrics.All);
    }

    private static Task<IReadOnlyList<PlaceWeatherResult>> BangkokAsync() =>
        FreshResultsAsync("forecast-single.json", new Place("bangkok", 13.754, 100.5014));

    [Fact]
    public async Task Default_card_in_vietnamese_celsius_shows_spec_default_fields_and_update_time_of_the_place()
    {
        var result = (await BangkokAsync())[0];
        var settings = new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese, SpecDefaults);

        var card = CardFormatter.Format(result, settings, now: FetchedAt.AddMinutes(5), Interval);

        Assert.Equal("Bangkok", card.Title);
        Assert.Equal("16°C", card.Temperature);           // 15.7 rounded
        Assert.Equal("U ám", card.Condition);             // WMO 3 = Overcast
        Assert.Equal(3, card.WeatherCode);
        Assert.Equal(["Cao 19° · Thấp 11°", "Mưa 0%"], card.Details);
        Assert.Equal("Cập nhật 19:46", card.FreshnessText);
        Assert.Equal(CardState.Fresh, card.State);
        Assert.Equal(0, card.OmittedDetails);
    }

    [Fact]
    public async Task English_fahrenheit_card_converts_temperatures_and_uses_new_york_local_time()
    {
        var results = await FreshResultsAsync("forecast-multi.json",
            new Place("bangkok", 13.754, 100.5014), new Place("tokyo", 35.6895, 139.6917),
            new Place("newyork", 40.7128, -74.006), new Place("sydney", -33.8688, 151.2093));
        var settings = new CardSettings("New York", TemperatureUnit.Fahrenheit, UiLanguage.English, SpecDefaults);

        var card = CardFormatter.Format(results[2], settings, now: FetchedAt.AddMinutes(5), Interval);

        // New York fixture: 0.2°C -> 32.36°F; max 7.9°C -> 46.22°F; min 0.1°C -> 32.18°F; WMO 0.
        // Rain: precipitation_probability_max of 22 December = 1% (differs from the current value 0% -> the value of the day is used).
        Assert.Equal("32°F", card.Temperature);
        Assert.Equal("Clear sky", card.Condition);
        Assert.Equal(["H 46° · L 32°", "Rain 1%"], card.Details);
        Assert.Equal("Updated 07:46", card.FreshnessText);
    }

    [Fact]
    public async Task Small_card_keeps_at_most_two_details_in_spec_priority_order_and_counts_the_rest()
    {
        var result = (await BangkokAsync())[0];
        var settings = new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese, Enum.GetValues<Metric>());

        var card = CardFormatter.Format(result, settings, now: FetchedAt.AddMinutes(5), Interval);

        // Bangkok fixture: feels like 15.3; wind 8.1 km/h from 72° (closest to East among 8 directions).
        // Measured on a real lock screen: below the temperature row there is only room for 2 secondary lines (1 detail line + 1 data time line).
        Assert.Equal(["Cảm nhận 15°", "Cao 19° · Thấp 11°"], card.Details);
        // Dropped: humidity, wind, pressure, UV, chance of rain, sun, hourly forecast, daily forecast.
        Assert.Equal(8, card.OmittedDetails);
    }

    [Fact]
    public async Task Wind_pressure_uv_and_sun_times_in_english_with_temperature_and_condition_turned_off()
    {
        var result = (await BangkokAsync())[0];
        var settings = new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.English,
            [Metric.Wind, Metric.Pressure, Metric.UvIndex, Metric.SunriseSunset, Metric.UpdatedAt]);

        var card = CardFormatter.Format(result, settings, now: FetchedAt.AddMinutes(5), Interval);

        Assert.Null(card.Temperature);
        Assert.Null(card.Condition);
        // Sunrise/sunset in Bangkok time: 06:29:14 / 17:20:31 (+07:00).
        Assert.Equal(["Wind 8 km/h E", "Pressure 1019 hPa"], card.Details);
        Assert.Equal(2, card.OmittedDetails); // UV, sun: no room on the small card
    }

    [Fact]
    public async Task Uv_and_sun_times_in_english()
    {
        var result = (await BangkokAsync())[0];
        var settings = new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.English, [Metric.UvIndex, Metric.SunriseSunset]);

        var card = CardFormatter.Format(result, settings, now: FetchedAt.AddMinutes(5), Interval);

        // Sunrise/sunset in Bangkok time: 06:29:14 / 17:20:31 (+07:00).
        Assert.Equal(["UV 0", "Sunrise 06:29 · Sunset 17:20"], card.Details);
    }

    [Fact]
    public async Task High_low_and_sun_times_follow_the_display_day_after_local_midnight()
    {
        var result = (await BangkokAsync())[0]; // observed 22 December 19:45 in Bangkok
        var settings = new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese,
            [Metric.HighLow, Metric.SunriseSunset]);

        // 23 December 01:00 in Bangkok = 22 December 18:00Z.
        var card = CardFormatter.Format(result, settings, now: DateTimeOffset.Parse("2026-12-23T01:00:00+07:00"), Interval);

        // Fixture of 23 December: max 18.9, min 15.0; sunrise 1797982184 = 06:29:44, sunset 1798021262 = 17:21:02 (+07:00).
        Assert.Equal(["Cao 19° · Thấp 15°", "Mọc 06:29 · Lặn 17:21"], card.Details);
    }

    // Independent source: WMO table at https://open-meteo.com/en/docs.
    [Theory]
    [InlineData(0, "Clear sky")]
    [InlineData(1, "Mainly clear")]
    [InlineData(2, "Partly cloudy")]
    [InlineData(3, "Overcast")]
    [InlineData(45, "Fog")]
    [InlineData(48, "Depositing rime fog")]
    [InlineData(51, "Light drizzle")]
    [InlineData(53, "Moderate drizzle")]
    [InlineData(55, "Dense drizzle")]
    [InlineData(56, "Light freezing drizzle")]
    [InlineData(57, "Dense freezing drizzle")]
    [InlineData(61, "Slight rain")]
    [InlineData(63, "Moderate rain")]
    [InlineData(65, "Heavy rain")]
    [InlineData(66, "Light freezing rain")]
    [InlineData(67, "Heavy freezing rain")]
    [InlineData(71, "Slight snowfall")]
    [InlineData(73, "Moderate snowfall")]
    [InlineData(75, "Heavy snowfall")]
    [InlineData(77, "Snow grains")]
    [InlineData(80, "Slight rain showers")]
    [InlineData(81, "Moderate rain showers")]
    [InlineData(82, "Violent rain showers")]
    [InlineData(85, "Slight snow showers")]
    [InlineData(86, "Heavy snow showers")]
    [InlineData(95, "Thunderstorm")]
    [InlineData(96, "Thunderstorm with slight hail")]
    [InlineData(97, "Heavy thunderstorm")]
    [InlineData(99, "Thunderstorm with heavy hail")]
    public void Every_documented_wmo_code_has_its_english_label_and_a_vietnamese_label(int code, string english)
    {
        Assert.Equal(english, WeatherCodes.Describe(code, UiLanguage.English));
        string vi = WeatherCodes.Describe(code, UiLanguage.Vietnamese);
        Assert.False(string.IsNullOrWhiteSpace(vi));
        Assert.NotEqual("Không rõ", vi);
    }

    [Fact]
    public void Undocumented_wmo_code_is_shown_as_unknown_instead_of_blank()
    {
        Assert.Equal("Không rõ", WeatherCodes.Describe(42, UiLanguage.Vietnamese));
        Assert.Equal("Unknown", WeatherCodes.Describe(42, UiLanguage.English));
    }

    [Fact]
    public void Small_card_contract_has_no_clock_or_date_field()
    {
        // Decision of 22 December: the lock screen already has a clock/date; the card only has a time that tells the age of the data (FreshnessText).
        var properties = typeof(SmallCard).GetProperties().Select(p => p.Name).OrderBy(n => n);
        Assert.Equal(
            ["Condition", "Details", "FreshnessText", "IsDay", "OmittedDetails", "State", "Temperature", "Title", "WeatherCode"],
            properties);
    }

    private static async Task<PlaceWeatherResult> OfflineBangkokAsync()
    {
        using var dir = new TempDir();
        var clock = new FixedTimeProvider(FetchedAt);
        var http = new FakeHttpHandler().RespondWithFixture("forecast-single.json").FailWithNetworkError().FailWithNetworkError();
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), clock);
        var bangkok = new Place("bangkok", 13.754, 100.5014);
        await service.RefreshAsync([bangkok], TestMetrics.All);
        clock.Now = FetchedAt.AddHours(2);
        return (await service.RefreshAsync([bangkok], TestMetrics.All))[0];
    }

    [Fact]
    public async Task Data_older_than_two_refresh_intervals_is_labelled_stale_with_its_update_time()
    {
        var result = (await BangkokAsync())[0];
        var settings = new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese, SpecDefaults);

        var notYet = CardFormatter.Format(result, settings, now: FetchedAt.AddMinutes(60), Interval);
        var stale = CardFormatter.Format(result, settings, now: FetchedAt.AddMinutes(61), Interval);

        Assert.Equal(CardState.Fresh, notYet.State);
        Assert.Equal(CardState.Stale, stale.State);
        Assert.Equal("Cũ · 19:46", stale.FreshnessText);
        Assert.Equal("16°C", stale.Temperature); // still shows the old values
    }

    [Fact]
    public async Task Failed_refresh_shows_cached_numbers_with_offline_label_and_data_time()
    {
        var result = await OfflineBangkokAsync();

        var vi = CardFormatter.Format(result, new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese, SpecDefaults),
            now: FetchedAt.AddHours(2), Interval);
        var en = CardFormatter.Format(result, new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.English, SpecDefaults),
            now: FetchedAt.AddHours(2), Interval);

        Assert.Equal(CardState.Offline, vi.State);
        Assert.Equal("Mất mạng · dữ liệu 19:46", vi.FreshnessText);
        Assert.Equal("16°C", vi.Temperature);
        Assert.Equal("Offline · data 19:46", en.FreshnessText);
    }

    [Fact]
    public void No_data_yet_still_produces_a_card_with_a_setup_message()
    {
        var result = new PlaceWeatherResult("bangkok", Freshness.NoData, null, null, "No such host is known.");

        var vi = CardFormatter.Format(result, new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese, SpecDefaults),
            now: FetchedAt, Interval);
        var en = CardFormatter.Format(result, new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.English, SpecDefaults),
            now: FetchedAt, Interval);

        Assert.Equal(CardState.NoData, vi.State);
        Assert.Equal("Bangkok", vi.Title);
        Assert.Null(vi.Temperature);
        Assert.Empty(vi.Details);
        Assert.Equal("Chưa có dữ liệu — mở app để thiết lập", vi.FreshnessText);
        Assert.Equal("No data yet — open the app to set up", en.FreshnessText);
    }

    // --- --

    [Fact]
    public async Task Real_six_variable_response_for_tokyo_gives_the_default_card_at_night()
    {
        // Real fixture with only the 6 variables of the default set, no hourly block.
        // current.time 1797946200 = 22:30 Asia/Tokyo; fetched at 13:32Z = 22:32 in Tokyo.
        var fetchedAt = DateTimeOffset.Parse("2026-12-22T13:32:00Z");
        using var dir = new TempDir();
        var http = new FakeHttpHandler().RespondWithFixture("forecast-default-metrics.json");
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(fetchedAt));
        var result = (await service.RefreshAsync([new Place("tokyo", 35.6895, 139.6917)], AppConfig.DefaultMetrics.ToList()))[0];

        var card = CardFormatter.Format(result,
            new CardSettings("Tokyo", TemperatureUnit.Celsius, UiLanguage.Vietnamese, AppConfig.DefaultMetrics),
            now: fetchedAt.AddMinutes(1), Interval);

        Assert.Equal(Freshness.Fresh, result.Freshness);
        Assert.Empty(result.Weather!.Hourly);
        Assert.Equal("5°C", card.Temperature);
        Assert.Equal("Gần như quang", card.Condition);                // WMO 1
        Assert.Equal(["Cao 11° · Thấp 1°", "Mưa 2%"], card.Details); // 11.1 / 0.9 / max 2%
        Assert.Equal("Cập nhật 22:32", card.FreshnessText);
        Assert.False(card.IsDay);                                       // is_day = 0
        Assert.Equal("crescent_moon", WeatherIcons.ImageFor(card.WeatherCode!.Value, card.IsDay));
    }

    [Fact]
    public async Task Rain_chance_is_the_daily_maximum_of_the_display_day()
    {
        var result = (await BangkokAsync())[0]; // 22 December: max 0%; 23 December: max 10%
        var settings = new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese, [Metric.PrecipitationChance]);

        var today = CardFormatter.Format(result, settings, now: FetchedAt.AddMinutes(5), Interval);
        var afterMidnight = CardFormatter.Format(result, settings, now: DateTimeOffset.Parse("2026-12-23T01:00:00+07:00"), Interval);

        Assert.Equal(["Mưa 0%"], today.Details);
        Assert.Equal(["Mưa 10%"], afterMidnight.Details);
    }

    private static async Task<PlaceWeatherResult> BangkokWithBodyAsync(string body)
    {
        using var dir = new TempDir();
        var http = new FakeHttpHandler().RespondWithBody(body);
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), new FixedTimeProvider(FetchedAt));
        return (await service.RefreshAsync([new Place("bangkok", 13.754, 100.5014)], TestMetrics.All))[0];
    }

    [Fact]
    public async Task A_missing_field_is_left_off_the_card_without_counting_as_cut_for_space()
    {
        string body = Fixtures.Read("forecast-single.json")
            .Replace("\"uv_index\":0.00", "\"uv_index\":null")
            .Replace("\"temperature_2m_min\":[10.5,15.0]", "\"temperature_2m_min\":[null,15.0]");
        var result = await BangkokWithBodyAsync(body);
        var settings = new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese,
            [Metric.Temperature, Metric.HighLow, Metric.UvIndex, Metric.PrecipitationChance, Metric.UpdatedAt]);

        var card = CardFormatter.Format(result, settings, now: FetchedAt.AddMinutes(5), Interval);

        Assert.Equal(CardState.Fresh, card.State);
        Assert.Equal("16°C", card.Temperature);
        Assert.Equal(["Mưa 0%"], card.Details); // HL without min, UV null -> each item is dropped separately
        Assert.Equal(0, card.OmittedDetails);
    }

    [Fact]
    public async Task Card_without_daily_data_still_shows_temperature_and_skips_daily_items()
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(Fixtures.Read("forecast-single.json"))!.AsObject();
        node.Remove("daily");
        var result = await BangkokWithBodyAsync(node.ToJsonString());

        var card = CardFormatter.Format(result,
            new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese, TestMetrics.SpecDefaults),
            now: FetchedAt.AddMinutes(5), Interval);

        Assert.Equal("16°C", card.Temperature);
        Assert.Empty(card.Details);
        Assert.Equal("Cập nhật 19:46", card.FreshnessText);
    }

    [Fact]
    public async Task Api_rejection_with_cache_has_its_own_data_error_label()
    {
        using var dir = new TempDir();
        var clock = new FixedTimeProvider(FetchedAt);
        var http = new FakeHttpHandler()
            .RespondWithFixture("forecast-single.json")
            .RespondWithFixture("forecast-error-400.json", System.Net.HttpStatusCode.BadRequest);
        var service = new WeatherService(new HttpClient(http), new JsonFileWeatherCache(dir.Path), clock);
        var bangkok = new Place("bangkok", 13.754, 100.5014);
        await service.RefreshAsync([bangkok], TestMetrics.All);
        clock.Now = FetchedAt.AddMinutes(30);
        var result = (await service.RefreshAsync([bangkok], TestMetrics.All))[0];

        var vi = CardFormatter.Format(result, new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese, SpecDefaults),
            now: clock.Now, Interval);
        var en = CardFormatter.Format(result, new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.English, SpecDefaults),
            now: clock.Now, Interval);

        Assert.Equal(CardState.DataError, vi.State);
        Assert.Equal("Lỗi dữ liệu · dữ liệu 19:46", vi.FreshnessText);
        Assert.Equal("Data error · data 19:46", en.FreshnessText);
        Assert.Equal("16°C", vi.Temperature); // keeps the cached values
    }

    [Fact]
    public async Task Cached_data_shown_at_startup_is_fresh_or_stale_by_age_not_offline()
    {
        using var dir = new TempDir();
        var cache = new JsonFileWeatherCache(dir.Path);
        var fresh = await BangkokAsync();
        cache.Save("bangkok", fresh[0].Weather!, FetchedAt);
        var stored = PlaceWeatherResult.FromStoredCache("bangkok", cache);
        var settings = new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese, SpecDefaults);

        Assert.Equal(CardState.Fresh, CardFormatter.Format(stored, settings, now: FetchedAt.AddMinutes(10), Interval).State);
        Assert.Equal(CardState.Stale, CardFormatter.Format(stored, settings, now: FetchedAt.AddMinutes(61), Interval).State);
        Assert.Equal(CardState.NoData,
            CardFormatter.Format(PlaceWeatherResult.FromStoredCache("never", cache), settings, now: FetchedAt, Interval).State);
    }

    [Fact]
    public async Task Card_carries_day_or_night_for_the_icon()
    {
        string night = Fixtures.Read("forecast-single.json").Replace("\"weather_code\":3,\"relative", "\"weather_code\":3,\"is_day\":0,\"relative");
        var card = CardFormatter.Format(await BangkokWithBodyAsync(night),
            new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese, SpecDefaults), now: FetchedAt, Interval);

        Assert.False(card.IsDay);
    }

    [Fact]
    public async Task Turning_off_update_time_hides_it_only_while_data_is_fresh()
    {
        var result = (await BangkokAsync())[0];
        var settings = new CardSettings("Bangkok", TemperatureUnit.Celsius, UiLanguage.Vietnamese, [Metric.Temperature]);

        var fresh = CardFormatter.Format(result, settings, now: FetchedAt.AddMinutes(5), Interval);
        var stale = CardFormatter.Format(result, settings, now: FetchedAt.AddMinutes(90), Interval);
        var offline = CardFormatter.Format(await OfflineBangkokAsync(), settings, now: FetchedAt.AddHours(2), Interval);

        Assert.Null(fresh.FreshnessText);
        Assert.Equal("Cũ · 19:46", stale.FreshnessText);
        Assert.Equal("Mất mạng · dữ liệu 19:46", offline.FreshnessText);
    }
}
