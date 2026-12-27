using System.Globalization;

namespace LockscreenWeather.Core;

/// <summary>
/// Dem luot goi Open-Meteo cua APP o TANG HTTP: MOI request that di qua handler
/// nay (ke ca lan thu lai ben trong WeatherService va request bi 4xx/5xx/timeout/loi mang) cong
/// AppQuota.CallsPerDetailRequest vao DailyCallCounter TRUOC khi gui, roi ghi 1 dong log kem tong moi
/// -> dong log va app-calls.json doi chieu duoc tung dong. Chi dung cho HttpClient cua man hinh Thoi tiet
/// (request chi tiet); geocoding KHONG dem.
/// </summary>
public sealed class DetailCallCountingHandler(DailyCallCounter counter, Action<string> log, HttpMessageHandler inner)
    : DelegatingHandler(inner)
{
    private int _sequence;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // Nguoi goi da huy truoc khi gui -> khong co request nao di, khong dem.
        cancellationToken.ThrowIfCancellationRequested();
        // Open-Meteo tinh theo so bien; nha khac moi request = 1 luot.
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
