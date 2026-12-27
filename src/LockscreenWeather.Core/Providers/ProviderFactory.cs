using System.Runtime.Versioning;

namespace LockscreenWeather.Core;

/// <summary>
/// Builds provider + backup for both processes. plain: Open-Meteo / MET. keyed: providers that need a key - its handler MUST have
/// redirects turned off (the key must not follow to another server); CreateHandlers builds the right configuration.
/// </summary>
public sealed class ProviderFactory(HttpClient plain, HttpClient keyed, string stateFolder, TimeProvider time, string? userAgent)
{
    /// <summary>Creates 2 HttpClients with the same wrapper (log / call counting).</summary>
    public static ProviderFactory Create(Func<HttpMessageHandler, HttpMessageHandler> wrap, string stateFolder, TimeProvider time, string version)
    {
        HttpClient Client(bool redirect) =>
            new(wrap(new HttpClientHandler { AllowAutoRedirect = redirect })) { Timeout = TimeSpan.FromSeconds(20) };
        return new ProviderFactory(Client(true), Client(false), stateFolder, time, ProjectInfo.UserAgent(version, ProjectInfo.RepositoryUrl));
    }

    public IWeatherProvider Provider(string id, string? key) => id switch
    {
        ProviderCatalog.WeatherApi => new WeatherApiProvider(keyed, key, time),
        ProviderCatalog.OpenWeather => new OpenWeatherProvider(keyed, key, time,
            new CappedCallCounter(Path.Combine(stateFolder, "openweather-calls.txt"), ProviderCatalog.OpenWeatherDailyCap, time).TryTake),
        ProviderCatalog.VisualCrossing => new VisualCrossingProvider(keyed, key, time),
        ProviderCatalog.Tomorrow => new TomorrowProvider(keyed, key, time),
        ProviderCatalog.PirateWeather => new PirateWeatherProvider(keyed, key, time),
        _ => new OpenMeteoProvider(plain),
    };

    /// <summary>Only Open-Meteo has a backup: when a BYOK provider fails, the user must see the error; the source is not changed silently.</summary>
    public IWeatherProvider? Fallback(string id) =>
        id == ProviderCatalog.OpenMeteo && userAgent is not null
            ? new MetNorwayProvider(plain, userAgent, Path.Combine(stateFolder, "cache-met"), time)
            : null;

    public WeatherService Service(string id, string? key, JsonFileWeatherCache cache) => new(Provider(id, key), Fallback(id), cache, time);

    /// <summary>Stored key of the selected provider (null if not needed / not entered).</summary>
    [SupportedOSPlatform("windows")]
    public string? SavedKey(string id) =>
        ProviderCatalog.Get(id).NeedsKey ? new ProviderKeyStore(Path.Combine(stateFolder, ProviderKeyStore.FileName)).Get(id) : null;

    /// <summary>"Test key" button: null = works, otherwise the reason (never contains the key).</summary>
    public async Task<LocalText?> TestKeyAsync(string id, string key, Place place, CancellationToken ct = default)
    {
        try
        {
            await Provider(id, key).FetchAsync([place], WeatherRequest.KeyTest, ct);
            return null;
        }
        catch (ProviderApiException ex) { return ex.Text ?? new LocalText("Error.Rejected", ProviderCatalog.Get(id).Name, ex.StatusCode); }
        catch (System.Text.Json.JsonException) { return new LocalText("Error.BadData"); }
        catch (Exception ex) when (ProviderHttp.IsTransient(ex, ct)) { return new LocalText("Error.NoConnection"); }
    }
}
