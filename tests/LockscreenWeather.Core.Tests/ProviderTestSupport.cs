using System.Net;

namespace LockscreenWeather.Core.Tests;

/// <summary>Answers per request; records the URL + headers that were sent.</summary>
internal sealed class RouteHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public List<HttpRequestMessage> Sent { get; } = [];
    public IEnumerable<string> Urls => Sent.Select(r => r.RequestUri!.AbsoluteUri);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Sent.Add(request);
        return Task.FromResult(respond(request));
    }

    public static HttpResponseMessage Json(string body, int status = 200) =>
        new((HttpStatusCode)status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Down() => throw new HttpRequestException("No such host is known.");
}
