using System.Net;
using System.Runtime.InteropServices;

namespace LockscreenWeather.Core.Tests;

// Bien HTTP gia: tra lai response that da ghi (fixture) hoac nem loi mang giong HttpClient that.
internal sealed class FakeHttpHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpResponseMessage>> _responses = new();
    public List<Uri> Requests { get; } = new();

    public FakeHttpHandler RespondWithFixture(string fixtureName, HttpStatusCode status = HttpStatusCode.OK)
    {
        string body = Fixtures.Read(fixtureName);
        _responses.Enqueue(() => new HttpResponseMessage(status)
        {
            Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json"),
        });
        return this;
    }

    public FakeHttpHandler FailWithNetworkError()
    {
        _responses.Enqueue(() => throw new HttpRequestException("No such host is known. (api.open-meteo.com:443)"));
        return this;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request.RequestUri!);
        // Loai exception rieng, code san pham khong bat -> test cau hinh thieu se hong ro rang, khong xanh gia.
        if (_responses.Count == 0)
            throw new FakeHttpExhaustedException();
        return Task.FromResult(_responses.Dequeue()());
    }

    public FakeHttpHandler RespondWithStatus(HttpStatusCode status)
    {
        _responses.Enqueue(() => new HttpResponseMessage(status) { Content = new StringContent("") });
        return this;
    }

    public FakeHttpHandler RespondWithBody(string body)
    {
        _responses.Enqueue(() => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json"),
        });
        return this;
    }
}

internal sealed class FakeHttpExhaustedException() : Exception("Test khong cau hinh them response nao.");

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
}

internal static class Fixtures
{
    public static string Read(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
}

internal sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "lsw-tests-" + Guid.NewGuid().ToString("N"));
    public TempDir() => Directory.CreateDirectory(Path);
    public void Dispose()
    {
        try { Directory.Delete(Path, recursive: true); } catch (IOException) { }
    }
}

internal static class TestMetrics
{
    public static readonly Metric[] All = Enum.GetValues<Metric>();

    /// <summary>Tap mac dinh: T, C, HL, PR, U (U = thoi diem cap nhat, khong phai UV).</summary>
    public static readonly Metric[] SpecDefaults =
        [Metric.Temperature, Metric.Condition, Metric.HighLow, Metric.PrecipitationChance, Metric.UpdatedAt];
}

/// <summary>Man hinh tieng Viet, don vi he met (nhiet do theo dia diem): cac test co truoc khi app co nhieu ngon ngu.</summary>
internal static class Screens
{
    public static readonly DisplaySettings Vietnamese = new(UiLanguage.Vietnamese, UnitSettings.Metric);

    public static WeatherScreen Build(PlaceWeatherResult result, PlaceConfig place, DateTimeOffset now, TimeSpan interval, TimeZoneInfo? machine = null) =>
        WeatherScreenModel.Build(result, place, AppConfig.Empty.DisplayFor(place, Vietnamese), now, interval, machine);
}

/// <summary>Be rong chu Segoe UI dam 14 px (co "Default" cua the). Chu Han / Kana / Hangul: 14 px moi chu.</summary>
internal static class TextWidth
{
    public static double SegoeBold14(string text)
    {
        const int Scale = 100;
        nint dc = CreateCompatibleDC(0), font = CreateFontW(-14 * Scale, 0, 0, 0, 700, 0, 0, 0, 1, 0, 0, 0, 0, "Segoe UI");
        SelectObject(dc, font);
        string latin = string.Concat(text.Where(c => c < 0x1100 || c is >= '\u1E00' and < '\u2E80'));
        GetTextExtentPoint32W(dc, latin, latin.Length, out var size);
        DeleteDC(dc);
        DeleteObject(font);
        return size.Width / (double)Scale + 14 * (text.Length - latin.Length);
    }

    private struct Extent { public int Width, Height; }

    [DllImport("gdi32")] private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32")] private static extern bool DeleteDC(nint dc);
    [DllImport("gdi32")] private static extern bool DeleteObject(nint o);
    [DllImport("gdi32")] private static extern nint SelectObject(nint dc, nint o);
    [DllImport("gdi32", CharSet = CharSet.Unicode)] private static extern bool GetTextExtentPoint32W(nint dc, string text, int length, out Extent size);
    [DllImport("gdi32", CharSet = CharSet.Unicode)]
    private static extern nint CreateFontW(int height, int width, int escapement, int orientation, int weight, uint italic, uint underline,
        uint strikeOut, uint charSet, uint outPrecision, uint clipPrecision, uint quality, uint pitchAndFamily, string face);
}
