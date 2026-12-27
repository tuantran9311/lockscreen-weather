using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LockscreenWeather.Core;

/// <summary>Cache record: data + fetch time (UTC) + provider (null = Open-Meteo, old file).</summary>
public sealed record CachedWeather(DateTimeOffset FetchedAt, WeatherSnapshot Weather, string? Provider = null);

/// <summary>
/// Local JSON cache, 1 file per place. The file name is a hash of the Id, so no Id can escape from the folder.
/// I/O errors are not thrown to the caller: failed read -> null, failed write -> returns an error description.
/// </summary>
public sealed class JsonFileWeatherCache(string directory)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    public void Save(string placeId, WeatherSnapshot weather, DateTimeOffset fetchedAt, string? provider = null)
    {
        Directory.CreateDirectory(directory);
        string path = PathFor(placeId);
        // Unique temporary name: two simultaneous writes for the same place do not overwrite each other's temporary file.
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

    /// <summary>Like Save, but returns an error description (null on success) instead of throwing.</summary>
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

    /// <summary>Returns null if there is none yet, the file is broken, a field is missing, or it cannot be read.</summary>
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

    /// <summary>Deletes records from disk that are past the retention limit of the provider that supplied the data.</summary>
    public void DeleteExpired(IEnumerable<string> placeIds, DateTimeOffset now)
    {
        foreach (string id in placeIds)
        {
            if (TryLoad(id) is not { } c || ProviderCatalog.Get(c.Provider).MaxCacheAge is not { } max || now - c.FetchedAt <= max) continue;
            try { File.Delete(PathFor(id)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    // Valid JSON with missing fields (old version / half written) counts as no cache.
    // Days/Hourly may be empty.
    private static bool IsComplete(CachedWeather? c) =>
        c is { Weather: { TimeZoneId: not null, Current: not null, Days: not null, Hourly: not null } }
        && c.FetchedAt != default;

    private string PathFor(string placeId)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(placeId));
        return Path.Combine(directory, "weather-" + Convert.ToHexStringLower(hash, 0, 12) + ".json");
    }
}
