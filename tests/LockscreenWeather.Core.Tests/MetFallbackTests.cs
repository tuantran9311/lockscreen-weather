using System.Net;

namespace LockscreenWeather.Core.Tests;

public class MetFallbackTests
{
    private const string Ua = "LockscreenWeather/0.9.0.0 (+https://example.org/repo)";
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-26T15:36:00Z"); // 00:36 on the 27th in Tokyo
    private static readonly Place Tokyo = new("tokyo", 35.68951234, 139.69171234, "Asia/Tokyo");

    private sealed class Rig : IDisposable
    {
        public TempDir Dir { get; } = new();
        public FixedTimeProvider Time { get; } = new(Now);
        public RouteHandler Http { get; }
        public Func<HttpResponseMessage> OpenMeteo = RouteHandler.Down;
        public Func<HttpRequestMessage, HttpResponseMessage> Met = _ => Forecast();
        public JsonFileWeatherCache Cache { get; }
        public ProviderFactory Factory { get; }

        public Rig(string? ua = Ua)
        {
            Http = new RouteHandler(r => r.RequestUri!.Host == "api.open-meteo.com" ? OpenMeteo()
                : r.RequestUri.AbsolutePath.Contains("sunrise") ? RouteHandler.Json(Fixtures.Read("met-sunrise.json")) : Met(r));
            var client = new HttpClient(Http);
            Cache = new JsonFileWeatherCache(Path.Combine(Dir.Path, "cache"));
            Factory = new ProviderFactory(client, client, Dir.Path, Time, ua);
        }

        public async Task<PlaceWeatherResult> Card(params Metric[] metrics) =>
            (await Factory.Service(ProviderCatalog.OpenMeteo, null, Cache).RefreshAsync([Tokyo], metrics))[0];

        public List<HttpRequestMessage> MetRequests => Http.Sent.Where(r => r.RequestUri!.Host == "api.met.no").ToList();
        public void Dispose() => Dir.Dispose();
    }

    private static HttpResponseMessage Forecast()
    {
        var r = RouteHandler.Json(Fixtures.Read("met-forecast.json"));
        r.Content.Headers.Expires = Now.AddMinutes(30);
        r.Content.Headers.TryAddWithoutValidation("Last-Modified", "Sat, 26 Dec 2026 15:07:36 GMT");
        return r;
    }

    [Fact]
    public async Task Open_meteo_ok_never_asks_met()
    {
        using var rig = new Rig { OpenMeteo = () => RouteHandler.Json(Fixtures.Read("forecast-single.json")) };
        Assert.Equal(ProviderCatalog.OpenMeteo, (await rig.Card()).Provider);
        Assert.Empty(rig.MetRequests);
    }

    [Theory]
    [InlineData(0, true)]    // offline
    [InlineData(503, true)]
    [InlineData(429, true)]
    [InlineData(400, false)]
    [InlineData(200, false)] // 200 but broken
    public async Task Fallback_runs_only_for_network_5xx_or_429(int status, bool used)
    {
        using var rig = new Rig();
        if (status != 0) rig.OpenMeteo = () => RouteHandler.Json("{}", status);
        var r = await rig.Card();
        Assert.Equal(used, rig.MetRequests.Count > 0);
        Assert.Equal(used ? (Freshness.Fresh, ProviderCatalog.MetNorway) : (Freshness.NoData, null), (r.Freshness, r.Provider));
    }

    [Fact]
    public async Task Recorded_response_is_parsed()
    {
        using var rig = new Rig();
        var w = (await rig.Factory.Service(ProviderCatalog.OpenMeteo, null, rig.Cache).FetchDetailAsync(Tokyo, rig.Cache)).Weather!;
        var c = w.Current;
        Assert.Equal((-0.4, -4.1, 2, 67, false), (c.Temperature, c.ApparentTemperature, c.WeatherCode, c.RelativeHumidity, c.IsDay));
        Assert.Equal(3.1 * 3.6, c.WindSpeedKmh!.Value, 6);
        Assert.Equal((1013.2, 296), (c.PressureHpa, c.WindDirectionDegrees));
        Assert.Null(c.UvIndex);
        Assert.Null(c.WindGustsKmh);
        Assert.Null(c.VisibilityMeters);
        Assert.Equal(48, w.Hourly.Count);
        var today = w.Today!;
        Assert.Equal(new DateOnly(2026, 12, 27), today.Date);
        Assert.NotNull(today.TemperatureMax);
        Assert.Null(today.PrecipitationProbabilityMax);
        Assert.Equal("06:49", today.Sunrise!.Value.ToString("HH:mm"));
        Assert.Null(w.Days[^1].TemperatureMax); // the last day is incomplete
    }

    // Afternoon: the part of the day that is over is not in the forecast -> high/low of the whole day must not be made up.
    [Fact]
    public void Partly_elapsed_today_has_no_high_low()
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(Fixtures.Read("met-forecast.json"))!;
        var series = node["properties"]!["timeseries"]!.AsArray();
        for (int i = 0; i < 14; i++) series.RemoveAt(0);
        var w = MetNorwayProvider.Parse(node.ToJsonString(), new PlaceZone("Asia/Tokyo", 32400), Now.AddHours(14));
        Assert.Null(w.Today!.TemperatureMax);
        Assert.NotNull(w.Days[1].TemperatureMax);
    }

    [Fact]
    public async Task Request_follows_met_terms()
    {
        using var rig = new Rig();
        await rig.Card();
        var r = Assert.Single(rig.MetRequests);
        Assert.Equal("https://api.met.no/weatherapi/locationforecast/2.0/complete?lat=35.6895&lon=139.6917", r.RequestUri!.AbsoluteUri);
        Assert.Equal(Ua, string.Join(" ", r.Headers.GetValues("User-Agent")));
    }

    [Fact]
    public async Task Same_place_is_asked_again_only_after_three_hours_with_if_modified_since()
    {
        using var rig = new Rig();
        await rig.Card();
        rig.Time.Now = Now.AddHours(2.9);
        var second = await rig.Card();
        Assert.Single(rig.MetRequests);
        Assert.Equal(Now, second.FetchedAt);                    // real time of the stored copy
        Assert.Equal(DateTimeOffset.Parse("2026-12-27T03:00:00+09:00"), second.Weather!.Current.ObservedAt); // but the "current" values follow the hour in progress

        rig.Time.Now = Now.AddHours(3.1);
        rig.Met = _ => new HttpResponseMessage(HttpStatusCode.NotModified);
        var third = await rig.Card();
        Assert.Equal("Sat, 26 Dec 2026 15:07:36 GMT", rig.MetRequests[1].Headers.GetValues("If-Modified-Since").Single());
        Assert.Equal((Freshness.Fresh, rig.Time.Now), (third.Freshness, third.FetchedAt));
    }

    [Theory, InlineData(429), InlineData(403)]
    public async Task Met_429_or_403_stops_every_request_for_three_hours(int status)
    {
        using var rig = new Rig();
        rig.Met = _ => RouteHandler.Json("", status);
        await rig.Card();
        await rig.Card();
        Assert.Single(rig.MetRequests);
        rig.Time.Now = Now.AddHours(3.1);
        await rig.Card();
        Assert.Equal(2, rig.MetRequests.Count);
    }

    [Theory, InlineData(0, RefreshFailure.Network), InlineData(429, RefreshFailure.ApiRejected)]
    public async Task When_both_fail_the_open_meteo_error_is_shown(int status, RefreshFailure expected)
    {
        using var rig = new Rig { OpenMeteo = () => RouteHandler.Json(Fixtures.Read("forecast-single.json")) };
        await rig.Card();
        rig.OpenMeteo = status == 0 ? RouteHandler.Down : () => RouteHandler.Json("{}", status);
        rig.Met = _ => RouteHandler.Down();
        var r = await rig.Card();
        Assert.Equal((Freshness.FromCache, expected, ProviderCatalog.OpenMeteo), (r.Freshness, r.Failure, r.Provider));
    }

    [Fact]
    public async Task Newer_open_meteo_cache_beats_an_older_met_copy()
    {
        using var rig = new Rig();
        await rig.Card();
        rig.Time.Now = Now.AddHours(1);
        rig.OpenMeteo = () => RouteHandler.Json(Fixtures.Read("forecast-single.json"));
        await rig.Card();
        rig.OpenMeteo = RouteHandler.Down;
        rig.Time.Now = Now.AddHours(1.5);
        var r = await rig.Card();
        Assert.Equal((ProviderCatalog.OpenMeteo, Now.AddHours(1)), (r.Provider, r.FetchedAt));
    }

    [Fact]
    public async Task Without_a_contact_address_met_is_never_asked()
    {
        using var rig = new Rig(ua: ProjectInfo.UserAgent("1", null));
        Assert.Equal(RefreshFailure.Network, (await rig.Card()).Failure);
        Assert.Empty(rig.MetRequests);
    }
}
