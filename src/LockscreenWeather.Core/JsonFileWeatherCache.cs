using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LockscreenWeather.Core;

/// <summary>Ban ghi cache: du lieu + thoi diem lay (UTC) + nha cung cap (null = Open-Meteo, file cu).</summary>
public sealed record CachedWeather(DateTimeOffset FetchedAt, WeatherSnapshot Weather, string? Provider = null);

/// <summary>
/// Cache JSON cuc bo, moi dia diem 1 file. Ten file bam tu Id nen Id la gi cung khong thoat ra ngoai thu muc.
/// Khong nem loi I/O ra ngoai: doc hong -> null, ghi hong -> tra ve mo ta loi.
/// </summary>
public sealed class JsonFileWeatherCache(string directory)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    public void Save(string placeId, WeatherSnapshot weather, DateTimeOffset fetchedAt, string? provider = null)
    {
        Directory.CreateDirectory(directory);
        string path = PathFor(placeId);
        // Ten tam duy nhat: hai lan ghi dong thoi cung dia diem khong dam len file tam cua nhau.
        string tmp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(tmp, JsonSerializer.Serialize(new CachedWeather(fetchedAt, weather, provider), Options));
            File.Move(tmp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }

    /// <summary>Nhu Save nhung tra mo ta loi (null neu thanh cong) thay vi nem.</summary>
    public string? TrySave(string placeId, WeatherSnapshot weather, DateTimeOffset fetchedAt, string? provider = null)
    {
        try
        {
            Save(placeId, weather, fetchedAt, provider);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"could not write the cache: {ex.Message}";
        }
    }

    /// <summary>Tra null neu chua co, file hong, thieu truong, hoac khong doc duoc.</summary>
    public CachedWeather? TryLoad(string placeId)
    {
        try
        {
            var cached = JsonSerializer.Deserialize<CachedWeather>(File.ReadAllText(PathFor(placeId)), Options);
            return IsComplete(cached) ? cached : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Xoa khoi dia cac ban ghi qua thoi han giu cua nha da cho du lieu do.</summary>
    public void DeleteExpired(IEnumerable<string> placeIds, DateTimeOffset now)
    {
        foreach (string id in placeIds)
        {
            if (TryLoad(id) is not { } c || ProviderCatalog.Get(c.Provider).MaxCacheAge is not { } max || now - c.FetchedAt <= max) continue;
            try { File.Delete(PathFor(id)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    // JSON hop le nhung thieu truong (ban cu / ghi do) thi coi nhu khong co cache.
    // Days/Hourly co the rong.
    private static bool IsComplete(CachedWeather? c) =>
        c is { Weather: { TimeZoneId: not null, Current: not null, Days: not null, Hourly: not null } }
        && c.FetchedAt != default;

    private string PathFor(string placeId)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(placeId));
        return Path.Combine(directory, "weather-" + Convert.ToHexStringLower(hash, 0, 12) + ".json");
    }
}
