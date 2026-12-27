using System.Globalization;
using System.Text.Json;

namespace LockscreenWeather.Core;

/// <summary>Result of a place search. Admin1 = first-level administrative area (province/state); may be null.</summary>
public sealed record GeoPlace(
    string Name,
    double Latitude,
    double Longitude,
    string TimeZoneId,
    string? Country,
    string? Admin1);

/// <summary>Finds places by name through the Open-Meteo Geocoding API (no API key needed).</summary>
public sealed class GeocodingClient(HttpClient http)
{
    private const string Endpoint = "https://geocoding-api.open-meteo.com/v1/search";

    public async Task<IReadOnlyList<GeoPlace>> SearchAsync(
        string name, string language, int count = 5, CancellationToken cancellationToken = default)
    {
        string url = $"{Endpoint}?name={Uri.EscapeDataString(name)}&count={count.ToString(CultureInfo.InvariantCulture)}" +
                     $"&language={Uri.EscapeDataString(language)}&format=json";
        using var response = await http.GetAsync(url, cancellationToken);
        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        if ((int)response.StatusCode is >= 400 and < 500)
            throw new OpenMeteoApiException((int)response.StatusCode, OpenMeteoParser.ReadErrorReason(body));
        response.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(body);
        // Nothing found: Open-Meteo leaves out the "results" field altogether.
        if (!doc.RootElement.TryGetProperty("results", out var results))
            return [];

        return results.EnumerateArray().Select(r => new GeoPlace(
            r.GetProperty("name").GetString()!,
            r.GetProperty("latitude").GetDouble(),
            r.GetProperty("longitude").GetDouble(),
            r.GetProperty("timezone").GetString()!,
            OptionalString(r, "country"),
            OptionalString(r, "admin1"))).ToList();
    }

    private static string? OptionalString(JsonElement e, string property) =>
        e.TryGetProperty(property, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
