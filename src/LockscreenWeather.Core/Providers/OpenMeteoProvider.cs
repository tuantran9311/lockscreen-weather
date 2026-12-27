using System.Text;
using System.Text.Json;

namespace LockscreenWeather.Core;

/// <summary>Open-Meteo: khong can key, gop toi da 4 dia diem trong 1 request.</summary>
public sealed class OpenMeteoProvider(HttpClient http) : IWeatherProvider
{
    private const string ForecastEndpoint = "https://api.open-meteo.com/v1/forecast";

    public ProviderInfo Info => ProviderCatalog.Get(ProviderCatalog.OpenMeteo);
    public int MaxPlacesPerFetch => WeatherService.MaxPlaces;

    public async Task<IReadOnlyList<ProviderData>> FetchAsync(IReadOnlyList<Place> places, WeatherRequest request, CancellationToken ct)
    {
        string url = request.Kind == FetchKind.Detail ? BuildDetailUrl(places.Single()) : BuildUrl(places, OpenMeteoVariables.For(request.Metrics));
        string body = await ProviderHttp.GetAsync(http, () => new HttpRequestMessage(HttpMethod.Get, url),
            (status, text) => new OpenMeteoApiException(status, OpenMeteoParser.ReadErrorReason(text)), ct);

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        // 1 dia diem -> object; nhieu dia diem -> mang, cung thu tu toa do da gui.
        JsonElement[] locations = root.ValueKind == JsonValueKind.Array ? [.. root.EnumerateArray()] : [root];
        if (locations.Length != places.Count)
            throw new JsonException($"Open-Meteo returned {locations.Length} places, expected {places.Count}.");
        return locations.Select(l => new ProviderData(OpenMeteoParser.ParseLocation(l))).ToList();
    }

    private static string BuildUrl(IReadOnlyList<Place> places, OpenMeteoVariableSet v)
    {
        string lat = string.Join(',', places.Select(p => ProviderHttp.Coord(p.Latitude)));
        string lon = string.Join(',', places.Select(p => ProviderHttp.Coord(p.Longitude)));
        var url = new StringBuilder($"{ForecastEndpoint}?latitude={lat}&longitude={lon}&current={string.Join(',', v.Current)}");
        // forecast_days=2: cao/thap + mua theo ngay dang hien thi ca khi cache qua nua dem.
        if (v.Daily.Count > 0) url.Append($"&daily={string.Join(',', v.Daily)}&forecast_days=2");
        if (v.Hourly.Count > 0) url.Append($"&hourly={string.Join(',', v.Hourly)}&forecast_hours=12");
        url.Append("&timezone=auto&timeformat=unixtime");
        return url.ToString();
    }

    // Man hinh Thoi tiet: 10 ngay (duoi moc 2 tuan cua Open-Meteo) + 24 gio TINH TU GIO HIEN TAI
    private static string BuildDetailUrl(Place place)
    {
        var v = OpenMeteoVariables.Detail;
        return $"{ForecastEndpoint}?latitude={ProviderHttp.Coord(place.Latitude)}&longitude={ProviderHttp.Coord(place.Longitude)}" +
               $"&current={string.Join(',', v.Current)}&hourly={string.Join(',', v.Hourly)}&daily={string.Join(',', v.Daily)}" +
               $"&forecast_days={WeatherService.DetailForecastDays}&forecast_hours={WeatherService.DetailForecastHours}&timezone=auto&timeformat=unixtime";
    }
}
