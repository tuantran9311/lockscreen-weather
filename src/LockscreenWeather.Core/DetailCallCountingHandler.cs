using System.Globalization;

namespace LockscreenWeather.Core;

/// <summary>
/// Counts the Open-Meteo calls of the APP at the HTTP LAYER: EVERY real request that passes through this
/// handler (including the retry inside WeatherService and requests that end in 4xx/5xx/timeout/network error) adds
/// AppQuota.CallsPerDetailRequest to DailyCallCounter BEFORE it is sent, then writes 1 log line with the new total
/// -> log lines and app-calls.json can be compared line by line. Used only for the HttpClient of the Weather screen
/// (detail requests); geocoding is NOT counted.
/// </summary>
public sealed class DetailCallCountingHandler(DailyCallCounter counter, Action<string> log, HttpMessageHandler inner)
    : DelegatingHandler(inner)
{
    private int _sequence;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // The caller cancelled before sending -> no request goes out, nothing is counted.
        cancellationToken.ThrowIfCancellationRequested();
        // Open-Meteo counts by number of variables; for other providers each request = 1 call.
        double calls = request.RequestUri?.Host == "api.open-meteo.com" ? AppQuota.CallsPerDetailRequest : 1;
        double total = counter.Add(calls);
        int n = Interlocked.Increment(ref _sequence);
        string head = $"detail request #{n} +{Format(calls)} -> today={Format(total)}";
        try
        {
            var response = await base.SendAsync(request, cancellationToken);
            log($"{head} HTTP {(int)response.StatusCode} {SafeLog.Target(request.RequestUri)}");
            return response;
        }
        catch (Exception ex)
        {
            log($"{head} ERROR {ex.GetType().Name} {SafeLog.Target(request.RequestUri)}");
            throw;
        }
    }

    private static string Format(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
