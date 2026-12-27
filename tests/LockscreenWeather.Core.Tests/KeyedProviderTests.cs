using System.Text.Json;

namespace LockscreenWeather.Core.Tests;

// Responses written by hand from the documentation of each provider - NOT YET recorded with a real account (see Fixtures/README.md).
public class KeyedProviderTests
{
    internal const string Key = "FAKE-KEY-0123456789";
    internal static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-27T03:30:00Z"); // 12:30 Tokyo
    internal static readonly Place Tokyo = new("tokyo", 35.6895, 139.6917, "Asia/Tokyo");
    private static readonly long T = Now.ToUnixTimeSeconds();
    private static readonly long Midnight = DateTimeOffset.Parse("2026-12-27T00:00:00+09:00").ToUnixTimeSeconds();
    private static readonly long Rise = DateTimeOffset.Parse("2026-12-27T06:49:00+09:00").ToUnixTimeSeconds();
    private static readonly long Set = DateTimeOffset.Parse("2026-12-27T16:34:00+09:00").ToUnixTimeSeconds();

    internal static string Body(string id, string path) => id switch
    {
        ProviderCatalog.WeatherApi => $$$"""
            {"location":{"tz_id":"Asia/Tokyo","localtime_epoch":{{{T}}} },
             "current":{"last_updated_epoch":{{{T}}},"temp_c":10.4,"feelslike_c":8.1,"is_day":1,"condition":{"code":1063},"humidity":55,"wind_kph":18.0,"wind_degree":315,
                        "gust_kph":36.0,"pressure_mb":1013.2,"uv":2.0,"vis_km":10.0,"dewpoint_c":1.5},
             "forecast":{"forecastday":[{"date":"2026-12-27","day":{"maxtemp_c":12.0,"mintemp_c":3.0,"daily_chance_of_rain":40,"daily_chance_of_snow":0,"uv":3.0,"condition":{"code":1003}},
               "astro":{"sunrise":"06:49 AM","sunset":"04:34 PM"},
               "hour":[{"time_epoch":{{{T - 1800}}},"temp_c":10.4,"chance_of_rain":40,"condition":{"code":1063},"is_day":1},{"time_epoch":{{{T - 9000}}},"temp_c":1,"is_day":1}]}]}}
            """,
        ProviderCatalog.OpenWeather when path.EndsWith("current") => $$$"""
            {"timezone":"Asia/Tokyo","timezone_offset":32400,"data":[{"dt":{{{T}}},"temp":10.4,"feels_like":8.1,"pressure":1013.2,"humidity":55,"dew_point":1.5,"uvi":2.0,
             "visibility":10000,"wind_speed":5.0,"wind_gust":10.0,"wind_deg":315,"weather":[{"id":500,"icon":"10d"}]}]}
            """,
        ProviderCatalog.OpenWeather when path.EndsWith("1day") => $$$"""
            {"timezone":"Asia/Tokyo","data":[{"dt":{{{Midnight + 43200}}},"sunrise":{{{Rise}}},"sunset":{{{Set}}},"temp":{"min":3.0,"max":12.0},"pop":0.4,"uvi":3.0,"weather":[{"id":802,"icon":"03d"}]}]}
            """,
        ProviderCatalog.OpenWeather => $$$"""
            {"timezone":"Asia/Tokyo","data":[{"dt":{{{T - 1800}}},"temp":10.4,"pop":0.4,"weather":[{"id":500,"icon":"10d"}]}],"next":"https://api.openweathermap.org/x?appid={{{Key}}}"}
            """,
        ProviderCatalog.VisualCrossing => $$$"""
            {"queryCost":1,"timezone":"Asia/Tokyo","tzoffset":9.0,
             "currentConditions":{"datetimeEpoch":{{{T}}},"temp":10.4,"feelslike":8.1,"humidity":55.0,"dew":1.5,"precip":0.5,"windspeed":18.0,"windgust":36.0,"winddir":315.0,
                                  "pressure":1013.2,"visibility":10.0,"uvindex":2.0,"icon":"rain"},
             "days":[{"datetimeEpoch":{{{Midnight}}},"tempmax":12.0,"tempmin":3.0,"precipprob":40.0,"sunriseEpoch":{{{Rise}}},"sunsetEpoch":{{{Set}}},"uvindex":3.0,"icon":"partly-cloudy-day",
                      "hours":[{"datetimeEpoch":{{{T - 1800}}},"temp":10.4,"precipprob":40.0,"precip":0.5,"icon":"rain"}]}]}
            """,
        ProviderCatalog.Tomorrow when path.EndsWith("realtime") => """
            {"data":{"time":"2026-12-27T03:30:00Z","values":{"temperature":10.4,"temperatureApparent":8.1,"weatherCode":4200,"humidity":55,"windSpeed":5.0,"windGust":10.0,
             "windDirection":315,"pressureSeaLevel":1013.2,"uvIndex":2,"visibility":10,"dewPoint":1.5}}}
            """,
        ProviderCatalog.Tomorrow => """
            {"timelines":{"daily":[{"time":"2026-12-26T21:00:00Z","values":{"temperatureMax":12.0,"temperatureMin":3.0,"precipitationProbabilityMax":40,"weatherCodeMax":1101,"uvIndexMax":3,
              "sunriseTime":"2026-12-26T21:49:00Z","sunsetTime":"2026-12-27T07:34:00Z"}}],
             "hourly":[{"time":"2026-12-27T03:00:00Z","values":{"temperature":10.4,"precipitationProbability":40,"weatherCode":4200}}]}}
            """,
        ProviderCatalog.PirateWeather => $$$"""
            {"timezone":"Asia/Tokyo","offset":9.0,
             "currently":{"time":{{{T}}},"icon":"rain","temperature":10.4,"apparentTemperature":8.1,"dewPoint":1.5,"humidity":0.55,"pressure":1013.2,"windSpeed":18.0,"windGust":36.0,
                          "windBearing":315,"uvIndex":2.0,"visibility":10.0,"precipIntensity":0.5},
             "hourly":{"data":[{"time":{{{T - 1800}}},"icon":"rain","precipIntensity":0.5,"temperature":10.4,"precipProbability":0.4}]},
             "daily":{"data":[{"time":{{{Midnight}}},"icon":"partly-cloudy-day","temperatureMax":12.0,"temperatureMin":3.0,"precipProbability":0.4,"sunriseTime":{{{Rise}}},"sunsetTime":{{{Set}}},"uvIndex":3.0}]}}
            """,
        _ => throw new ArgumentException(id),
    };

    public static TheoryData<string> Ids => [.. ProviderCatalog.Selectable.Where(p => p.NeedsKey).Select(p => p.Id)];

    internal static (ProviderFactory Factory, RouteHandler Http) Build(TempDir dir, Func<HttpRequestMessage, HttpResponseMessage> respond, TimeProvider? time = null, string? userAgent = null)
    {
        var handler = new RouteHandler(respond);
        var http = new HttpClient(handler);
        return (new ProviderFactory(http, http, dir.Path, time ?? new FixedTimeProvider(Now), userAgent), handler);
    }

    private static async Task<(WeatherSnapshot W, RouteHandler Http)> Fetch(string id, FetchKind kind, Func<string, string>? edit = null)
    {
        using var dir = new TempDir();
        var (factory, http) = Build(dir, r => RouteHandler.Json((edit ?? (b => b))(Body(id, r.RequestUri!.AbsolutePath))));
        var data = await factory.Provider(id, Key).FetchAsync([Tokyo], new WeatherRequest(kind, []), default);
        return (Assert.Single(data).Weather, http);
    }

    // Every provider describes THE SAME weather -> after unit conversion the values must be equal.
    [Theory, MemberData(nameof(Ids))]
    public async Task Units_and_fields_are_normalised(string id)
    {
        var (w, _) = await Fetch(id, FetchKind.Detail);

        Assert.Equal("Asia/Tokyo", w.TimeZoneId);
        var c = w.Current;
        Assert.Equal(DateTimeOffset.Parse("2026-12-27T12:30:00+09:00"), c.ObservedAt);
        Assert.Equal(TimeSpan.FromHours(9), c.ObservedAt.Offset);
        Assert.Equal((10.4, 8.1, 61, 55), (c.Temperature, c.ApparentTemperature, c.WeatherCode, c.RelativeHumidity));
        Assert.Equal(18.0, c.WindSpeedKmh!.Value, 3);
        Assert.Equal(36.0, c.WindGustsKmh!.Value, 3);
        Assert.Equal((315, 1013.2, 2.0, 1.5, 10000.0), (c.WindDirectionDegrees, c.PressureHpa, c.UvIndex, c.DewPoint, c.VisibilityMeters));
        Assert.False(WeatherBackdrop.IsNight(w));

        var d = Assert.Single(w.Days);
        Assert.Equal((new DateOnly(2026, 12, 27), 12.0, 3.0, 40, 2, 3.0), (d.Date, d.TemperatureMax, d.TemperatureMin, d.PrecipitationProbabilityMax, d.WeatherCode, d.UvIndexMax));
        Assert.Equal(DateTimeOffset.Parse("2026-12-27T06:49:00+09:00"), d.Sunrise);
        Assert.Equal(DateTimeOffset.Parse("2026-12-27T16:34:00+09:00"), d.Sunset);

        var h = Assert.Single(w.Hourly); // past hours are dropped
        Assert.Equal((DateTimeOffset.Parse("2026-12-27T12:00:00+09:00"), 10.4, 40, 61), (h.Time, h.Temperature, h.PrecipitationProbability, h.WeatherCode));
    }

    [Theory]
    [InlineData(ProviderCatalog.WeatherApi, 1, 1, 1)]
    [InlineData(ProviderCatalog.OpenWeather, 2, 3, 1)]
    [InlineData(ProviderCatalog.VisualCrossing, 1, 1, 1)]
    [InlineData(ProviderCatalog.Tomorrow, 2, 2, 1)]
    [InlineData(ProviderCatalog.PirateWeather, 1, 1, 1)]
    public async Task Requests_per_fetch_match_the_quota_table(string id, int card, int detail, int test)
    {
        Assert.Equal(card, ProviderCatalog.Get(id).CallsPerCard);
        Assert.Equal(card, (await Fetch(id, FetchKind.Card)).Http.Sent.Count);
        Assert.Equal(detail, (await Fetch(id, FetchKind.Detail)).Http.Sent.Count);
        Assert.Equal(test, (await Fetch(id, FetchKind.KeyTest)).Http.Sent.Count);
    }

    [Theory, MemberData(nameof(Ids))]
    public async Task Key_travels_as_documented_and_only_over_https(string id)
    {
        var (_, http) = await Fetch(id, FetchKind.Detail);
        bool header = id is ProviderCatalog.Tomorrow or ProviderCatalog.PirateWeather;
        Assert.All(http.Sent, r =>
        {
            Assert.Equal("https", r.RequestUri!.Scheme);
            Assert.StartsWith(ProviderCatalog.Get(id).ApiBase, r.RequestUri.AbsoluteUri);
            Assert.Equal(!header, r.RequestUri.AbsoluteUri.Contains(Key));
            Assert.Equal(header, r.Headers.TryGetValues("apikey", out var v) && v.Single() == Key);
        });
    }

    // Optional field missing -> null, nothing is made up, the rest of the card stays intact.
    [Theory, MemberData(nameof(Ids))]
    public async Task Missing_optional_fields_become_null(string id)
    {
        var optional = new[] { "feelslike_c", "feels_like", "feelslike", "temperatureApparent", "apparentTemperature", "humidity", "uv", "uvi", "uvindex", "uvIndex", "condition", "weather", "weatherCode", "icon",
            "maxtemp_c", "max", "tempmax", "temperatureMax", "sunrise", "sunriseEpoch", "sunriseTime" };
        var (w, _) = await Fetch(id, FetchKind.Card, b => optional.Aggregate(b, (s, f) => s.Replace($"\"{f}\":", $"\"no_{f}\":")));
        Assert.Equal(10.4, w.Current.Temperature);
        Assert.Null(w.Current.ApparentTemperature);
        Assert.Null(w.Current.RelativeHumidity);
        Assert.Null(w.Current.UvIndex);
        Assert.Equal("Không rõ", WeatherCodes.Describe(w.Current.WeatherCode, UiLanguage.Vietnamese));
        Assert.Null(w.Days[0].TemperatureMax);
        Assert.Null(w.Days[0].Sunrise);
    }

    [Theory, MemberData(nameof(Ids))]
    public async Task Missing_temperature_is_bad_data(string id) =>
        await Assert.ThrowsAsync<JsonException>(() => Fetch(id, FetchKind.Card, b => b.Replace("\"temp_c\":", "\"x\":").Replace("\"temp\":", "\"x\":").Replace("\"temperature\":", "\"x\":")));

    [Fact]
    public async Task Pirate_minus_999_means_no_data()
    {
        var (w, _) = await Fetch(ProviderCatalog.PirateWeather, FetchKind.Card, b => b.Replace("\"uvIndex\":2.0", "\"uvIndex\":-999").Replace("\"visibility\":10.0", "\"visibility\":-999"));
        Assert.Null(w.Current.UvIndex);
        Assert.Null(w.Current.VisibilityMeters);
    }

    [Fact]
    public async Task Tomorrow_without_a_saved_time_zone_sends_nothing()
    {
        using var dir = new TempDir();
        var (factory, http) = Build(dir, _ => throw new InvalidOperationException());
        await Assert.ThrowsAsync<JsonException>(() => factory.Provider(ProviderCatalog.Tomorrow, Key).FetchAsync([Tokyo with { TimeZone = null }], new(FetchKind.Card, []), default));
        Assert.Empty(http.Sent);
    }

    // Each provider, every error branch: right label, no retry for 4xx, and the message does not contain the key even if the server repeats it.
    [Theory]
    [InlineData(ProviderCatalog.WeatherApi, 401, """{"error":{"code":2006,"message":"FAKE-KEY-0123456789"}}""", "không hợp lệ")]
    [InlineData(ProviderCatalog.WeatherApi, 403, """{"error":{"code":2007,"message":"quota"}}""", "Hết hạn mức")]
    [InlineData(ProviderCatalog.WeatherApi, 403, """{"error":{"code":2008,"message":"disabled"}}""", "không hợp lệ")]
    [InlineData(ProviderCatalog.WeatherApi, 400, """{"error":{"code":1006,"message":"no location"}}""", "từ chối")]
    [InlineData(ProviderCatalog.OpenWeather, 401, """{"cod":401,"message":"FAKE-KEY-0123456789"}""", "không hợp lệ")]
    [InlineData(ProviderCatalog.OpenWeather, 429, "{}", "Hết hạn mức")]
    [InlineData(ProviderCatalog.VisualCrossing, 401, "Invalid API key FAKE-KEY-0123456789", "không hợp lệ")]
    [InlineData(ProviderCatalog.VisualCrossing, 429, "too many", "Hết hạn mức")]
    [InlineData(ProviderCatalog.Tomorrow, 401, """{"code":401001,"message":"FAKE-KEY-0123456789"}""", "không hợp lệ")]
    [InlineData(ProviderCatalog.Tomorrow, 403, "{}", "không hợp lệ")]
    [InlineData(ProviderCatalog.Tomorrow, 429, "{}", "Hết hạn mức")]
    [InlineData(ProviderCatalog.PirateWeather, 401, """{"message":"Unauthorized"}""", "không hợp lệ")]
    [InlineData(ProviderCatalog.PirateWeather, 429, "{}", "Hết hạn mức")]
    public async Task Rejections_are_data_errors_with_a_reason(string id, int status, string body, string reason)
    {
        using var dir = new TempDir();
        var (factory, http) = Build(dir, _ => RouteHandler.Json(body, status), userAgent: "ua");
        var r = (await factory.Service(id, Key, new JsonFileWeatherCache(dir.Path)).RefreshAsync([Tokyo], []))[0];

        Assert.Equal((Freshness.NoData, RefreshFailure.ApiRejected, FailureClass.DataError), (r.Freshness, r.Failure, r.Failure.Classify()));
        Assert.Contains(reason, r.ErrorText!.In(UiLanguage.Vietnamese));
        Assert.DoesNotContain(Key, r.Error);
        Assert.All(Languages.All, l => Assert.DoesNotContain(Key, r.ErrorText.In(l.Language)));
        Assert.Single(http.Sent); // no retry, no change to another source
    }

    [Theory, MemberData(nameof(Ids))]
    public async Task Network_failure_is_offline_and_never_switches_source(string id)
    {
        using var dir = new TempDir();
        var (factory, http) = Build(dir, _ => RouteHandler.Down(), userAgent: "ua");
        var results = await factory.Service(id, Key, new JsonFileWeatherCache(dir.Path)).RefreshAsync([Tokyo, Tokyo with { Id = "b" }], []);

        Assert.All(results, r => Assert.Equal((Freshness.NoData, RefreshFailure.Network), (r.Freshness, r.Failure)));
        Assert.Equal(2, http.Sent.Count); // 1 try + 1 retry; the 2nd place is not asked any more
        Assert.All(http.Urls, u => Assert.StartsWith(ProviderCatalog.Get(id).ApiBase, u));
    }

    [Theory, MemberData(nameof(Ids))]
    public async Task Broken_body_is_a_data_error(string id)
    {
        using var dir = new TempDir();
        var (factory, _) = Build(dir, _ => RouteHandler.Json("<html>"));
        var r = (await factory.Service(id, Key, new JsonFileWeatherCache(dir.Path)).RefreshAsync([Tokyo], []))[0];
        Assert.Equal(RefreshFailure.InvalidResponse, r.Failure);
    }

    [Theory, MemberData(nameof(Ids))]
    public async Task Without_a_key_nothing_is_sent(string id)
    {
        using var dir = new TempDir();
        var (factory, http) = Build(dir, _ => throw new InvalidOperationException());
        var r = (await factory.Service(id, null, new JsonFileWeatherCache(dir.Path)).RefreshAsync([Tokyo], []))[0];

        Assert.Empty(http.Sent);
        Assert.Equal(RefreshFailure.MissingKey, r.Failure);
        var s = Screens.Build(r, new PlaceConfig("tokyo", "Tokyo", 1, 1, null, []), Now, TimeSpan.FromMinutes(30));
        Assert.Equal(("Chưa có dữ liệu", false), (s.StatusText, s.CanRetry));
        Assert.Contains(ProviderCatalog.Get(id).Name, s.ErrorDetail);
    }

    [Fact]
    public async Task One_bad_place_does_not_block_the_others()
    {
        using var dir = new TempDir();
        var (factory, _) = Build(dir, r => r.RequestUri!.AbsoluteUri.Contains("q=1,") ? RouteHandler.Json("{}", 400) : RouteHandler.Json(Body(ProviderCatalog.WeatherApi, "")));
        var results = await factory.Service(ProviderCatalog.WeatherApi, Key, new JsonFileWeatherCache(dir.Path)).RefreshAsync([new Place("bad", 1, 1), Tokyo], []);
        Assert.Equal([Freshness.NoData, Freshness.Fresh], results.Select(r => r.Freshness));
    }

    [Fact]
    public async Task Key_test_reports_ok_or_the_reason()
    {
        using var dir = new TempDir();
        var (ok, _) = Build(dir, _ => RouteHandler.Json(Body(ProviderCatalog.WeatherApi, "")));
        Assert.Null(await ok.TestKeyAsync(ProviderCatalog.WeatherApi, Key, Tokyo));
        var (bad, _) = Build(dir, _ => RouteHandler.Json("{}", 401));
        Assert.Contains("không hợp lệ", (await bad.TestKeyAsync(ProviderCatalog.WeatherApi, Key, Tokyo))!.In(UiLanguage.Vietnamese));
        var (down, _) = Build(dir, _ => RouteHandler.Down());
        Assert.Contains("Không kết nối", (await down.TestKeyAsync(ProviderCatalog.WeatherApi, Key, Tokyo))!.In(UiLanguage.Vietnamese));
    }

    [Fact]
    public void Keyed_client_does_not_follow_redirects()
    {
        var made = new List<HttpClientHandler>();
        ProviderFactory.Create(h => { made.Add((HttpClientHandler)h); return h; }, "x", TimeProvider.System, "0");
        Assert.Equal([true, false], made.Select(h => h.AllowAutoRedirect));
    }
}

public class ConditionCodeTests
{
    // Every code in the documentation of each provider must have a meaning in the app; unknown code -> no guessing.
    [Fact]
    public void Every_documented_code_is_known()
    {
        int[] weatherApi = [1000, 1003, 1006, 1009, 1012, 1015, 1018, 1021, 1024, 1027, 1030, 1033, 1036, 1039, 1042, 1045, 1048, 1063, 1066, 1069, 1072, 1087, 1114, 1117, 1135, 1147, 1150, 1153, 1168, 1171,
            1180, 1183, 1186, 1189, 1192, 1195, 1198, 1201, 1204, 1207, 1210, 1213, 1216, 1219, 1222, 1225, 1237, 1240, 1243, 1246, 1249, 1252, 1255, 1258, 1261, 1264, 1273, 1276, 1279, 1282];
        int[] openWeather = [200, 201, 202, 210, 211, 212, 221, 230, 231, 232, 300, 301, 302, 310, 311, 312, 313, 314, 321, 500, 501, 502, 503, 504, 511, 520, 521, 522, 531,
            600, 601, 602, 611, 612, 613, 615, 616, 620, 621, 622, 701, 711, 721, 731, 741, 751, 761, 771, 781, 800, 801, 802, 803, 804];
        int[] tomorrow = [1000, 1001, 1100, 1101, 1102, 2000, 2100, 4000, 4001, 4200, 4201, 5000, 5001, 5100, 5101, 6000, 6001, 6200, 6201, 7000, 7101, 7102, 8000];
        string[] icons = ["snow", "snow-showers-day", "snow-showers-night", "thunder-rain", "thunder-showers-day", "thunder-showers-night", "rain", "showers-day", "showers-night", "fog", "cloudy",
            "partly-cloudy-day", "partly-cloudy-night", "clear-day", "clear-night", "sleet", "hail", "thunderstorm", "tornado"];
        var all = weatherApi.Select(c => ($"wapi {c}", ConditionCodes.FromWeatherApi(c)))
            .Concat(openWeather.Select(c => ($"ow {c}", ConditionCodes.FromOpenWeather(c))))
            .Concat(tomorrow.Select(c => ($"tm {c}", ConditionCodes.FromTomorrow(c))))
            .Concat(icons.Select(c => ($"icon {c}", ConditionCodes.FromIcon(c, null, null))));
        Assert.All(all, x =>
        {
            Assert.NotEqual("Unknown", WeatherCodes.Describe(x.Item2, UiLanguage.English));
            Assert.NotNull(WeatherBackdrop.GroupFor(x.Item2));
            Assert.NotEqual("thermometer", WeatherIcons.ImageFor(x.Item2, true));
        });
    }

    [Fact]
    public void Unknown_codes_are_not_guessed()
    {
        Assert.All(new[] { ConditionCodes.FromWeatherApi(9999), ConditionCodes.FromOpenWeather(762), ConditionCodes.FromTomorrow(0), ConditionCodes.FromTomorrow(null),
            ConditionCodes.FromIcon("plague", 1, 1), ConditionCodes.FromIcon("wind", null, null), ConditionCodes.FromMet("plague_day"), ConditionCodes.FromMet(null) },
            c => Assert.Equal(ConditionCodes.Unknown, c));
    }

    [Theory]
    [InlineData("rain", 1.0, null, 61)]
    [InlineData("rain", 5.0, null, 63)]
    [InlineData("rain", 9.0, null, 65)]
    [InlineData("wind", null, 10.0, 0)]
    [InlineData("wind", null, 50.0, 2)]
    [InlineData("wind", null, 95.0, 3)]
    public void Rain_uses_intensity_and_wind_uses_cloud_cover(string icon, double? rain, double? cloud, int expected) =>
        Assert.Equal(expected, ConditionCodes.FromIcon(icon, rain, cloud));

    [Theory]
    [InlineData("partlycloudy_night", 2)]
    [InlineData("lightrainshowersandthunder_day", 95)]
    [InlineData("heavysnow", 75)]
    [InlineData("lightsleet", 68)]
    public void Met_symbols(string symbol, int expected) => Assert.Equal(expected, ConditionCodes.FromMet(symbol));
}
