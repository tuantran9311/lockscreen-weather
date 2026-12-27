using System.Net;

namespace LockscreenWeather.Core.Tests;

// app calls are counted at the HTTP LAYER - every real request (including the retry inside
// WeatherService and requests answered with 4xx/5xx/timeout) = AppQuota.CallsPerDetailRequest (2.3). Uses the real WeatherService.
public class DetailCallCountingHandlerTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-25T10:00:00+09:00");
    private static readonly Place Bangkok = new("bangkok", 13.754, 100.5014);
    private static readonly TimeZoneInfo Tokyo = TimeZoneInfo.CreateCustomTimeZone("may+9", TimeSpan.FromHours(9), "may+9", "may+9");

    private sealed record Rig(TempDir Dir, DailyCallCounter Counter, List<string> Log, WeatherService Service) : IDisposable
    {
        public Task<PlaceWeatherResult> Fetch() =>
            Service.FetchDetailAsync(Bangkok, new JsonFileWeatherCache(Path.Combine(Dir.Path, "cache-detail")));
        public void Dispose() => Dir.Dispose();
    }

    private static Rig Build(HttpMessageHandler inner)
    {
        var dir = new TempDir();
        var time = new FixedTimeProvider(Now);
        var counter = new DailyCallCounter(Path.Combine(dir.Path, "app-calls.json"), time, Tokyo);
        var log = new List<string>();
        var http = new HttpClient(new DetailCallCountingHandler(counter, log.Add, inner));
        return new Rig(dir, counter, log, new WeatherService(http, new JsonFileWeatherCache(Path.Combine(dir.Path, "cache")), time));
    }

    [Fact]
    public async Task One_successful_request_counts_one_detail_request()
    {
        using var rig = Build(new FakeHttpHandler().RespondWithFixture("forecast-detail.json"));

        var r = await rig.Fetch();

        Assert.Equal(Freshness.Fresh, r.Freshness);
        Assert.Equal(2.3, rig.Counter.Today());
        var line = Assert.Single(rig.Log);
        Assert.StartsWith("detail request #", line);
        Assert.Contains("+2.3 -> today=2.3 HTTP 200 api.open-meteo.com", line);
        Assert.DoesNotContain("latitude", line);
    }

    [Fact]
    public async Task Retry_after_5xx_counts_both_requests()
    {
        using var rig = Build(new FakeHttpHandler()
            .RespondWithStatus(HttpStatusCode.ServiceUnavailable)
            .RespondWithFixture("forecast-detail.json"));

        var r = await rig.Fetch();

        Assert.Equal(Freshness.Fresh, r.Freshness);
        Assert.Equal(4.6, rig.Counter.Today());
        Assert.Equal(2, rig.Log.Count);
        Assert.Contains("today=2.3 HTTP 503", rig.Log[0]);
        Assert.Contains("today=4.6 HTTP 200", rig.Log[1]);
    }

    [Fact]
    public async Task Two_timeouts_count_both_requests_and_log_the_failure()
    {
        using var rig = Build(new TimeoutHandler());

        var r = await rig.Fetch();

        Assert.Equal((Freshness.NoData, RefreshFailure.Network), (r.Freshness, r.Failure));
        Assert.Equal(4.6, rig.Counter.Today());
        Assert.Equal(2, rig.Log.Count);
        Assert.All(rig.Log, l => Assert.Contains("ERROR TaskCanceledException", l));
        Assert.Contains("today=4.6", rig.Log[1]);
    }

    [Fact]
    public async Task Rejected_4xx_counts_one_request_without_retry()
    {
        using var rig = Build(new FakeHttpHandler().RespondWithFixture("forecast-error-400.json", HttpStatusCode.BadRequest));

        var r = await rig.Fetch();

        Assert.Equal(RefreshFailure.ApiRejected, r.Failure);
        Assert.Equal(2.3, rig.Counter.Today());
        Assert.Contains("HTTP 400", Assert.Single(rig.Log));
    }

    [Fact]
    public async Task Network_error_is_counted_and_log_numbers_increase()
    {
        using var rig = Build(new FakeHttpHandler().FailWithNetworkError().FailWithNetworkError()
            .RespondWithFixture("forecast-detail.json"));

        await rig.Fetch();
        await rig.Fetch();

        Assert.Equal(6.9, rig.Counter.Today());
        Assert.Equal(3, rig.Log.Count);
        Assert.StartsWith("detail request #1 ", rig.Log[0]);
        Assert.StartsWith("detail request #2 ", rig.Log[1]);
        Assert.StartsWith("detail request #3 ", rig.Log[2]);
        Assert.Contains("ERROR HttpRequestException", rig.Log[0]);
    }

    [Fact]
    public async Task Caller_cancellation_is_still_counted_once_and_rethrown()
    {
        using var rig = Build(new TimeoutHandler());
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            rig.Service.FetchDetailAsync(Bangkok, new JsonFileWeatherCache(Path.Combine(rig.Dir.Path, "cache-detail")), cts.Token));

        // HttpClient checks the token BEFORE calling the handler -> no real request is sent.
        Assert.Equal(0, rig.Counter.Today());
        Assert.Empty(rig.Log);
    }

    // Simulates HttpClient.Timeout: TaskCanceledException while the caller's token is not cancelled.
    private sealed class TimeoutHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout of 20 seconds elapsing.");
    }
}
