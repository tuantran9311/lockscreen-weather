using System.Text.Json;

namespace LockscreenWeather.Core;

/// <summary>
/// Common part of all providers: cache, error classes, backup. The specific provider is behind IWeatherProvider.
/// fallback is asked only when the main provider has a network error/timeout/5xx or 429 (ShouldFallBack).
/// </summary>
public sealed class WeatherService(IWeatherProvider provider, IWeatherProvider? fallback, JsonFileWeatherCache cache, TimeProvider time)
{
    /// <summary>Open-Meteo, without backup.</summary>
    public WeatherService(HttpClient http, JsonFileWeatherCache cache, TimeProvider time)
        : this(new OpenMeteoProvider(http), null, cache, time) { }

    /// <summary>Limit of all widgets on the lock screen = maximum number of places.</summary>
    public const int MaxPlaces = 4;

    public const int DetailForecastDays = 10;
    public const int DetailForecastHours = 24;

    /// <summary>
    /// Always returns exactly 1 result per place, in the same order. Network/API errors are not thrown to the caller:
    /// place with a cache -> FromCache, without a cache -> NoData; Failure tells the kind of error.
    /// metrics: union of the metrics that are on for all places -> decides which variables are requested from the API.
    /// </summary>
    public async Task<IReadOnlyList<PlaceWeatherResult>> RefreshAsync(
        IReadOnlyList<Place> places, IReadOnlyCollection<Metric> metrics, CancellationToken cancellationToken = default)
    {
        if (places.Count == 0) return [];
        ArgumentOutOfRangeException.ThrowIfGreaterThan(places.Count, MaxPlaces, nameof(places));

        return await FetchIntoAsync(places, new WeatherRequest(FetchKind.Card, metrics), cache, cancellationToken);
    }

    /// <summary>
    /// Weather screen of the app: 1 place, plus the hourly forecast. Written to the detailCache passed by the caller
    /// (LocalState/cache-detail), NOT to the widget cache of the provider. Errors are handled like in RefreshAsync.
    /// </summary>
    public async Task<PlaceWeatherResult> FetchDetailAsync(
        Place place, JsonFileWeatherCache detailCache, CancellationToken cancellationToken = default)
    {
        var results = await FetchIntoAsync([place], WeatherRequest.Detail, detailCache, cancellationToken);
        return results[0];
    }

    private async Task<IReadOnlyList<PlaceWeatherResult>> FetchIntoAsync(
        IReadOnlyList<Place> places, WeatherRequest request, JsonFileWeatherCache target, CancellationToken ct)
    {
        var results = new List<PlaceWeatherResult>(places.Count);
        Exception? stop = null; // error common to all places (network, key, quota) -> ask no further, spend no calls
        foreach (var chunk in places.Chunk(provider.MaxPlacesPerFetch))
        {
            var failure = stop;
            if (failure is null)
            {
                try
                {
                    results.AddRange(await FetchAndSaveAsync(provider, chunk, request, target, ct));
                    continue;
                }
                catch (Exception ex) when (IsFetchFailure(ex, ct))
                {
                    failure = ex;
                    if (ProviderHttp.IsTransient(ex, ct) || ex is ProviderApiException { AffectsEveryPlace: true }) stop = ex;
                }
            }
            results.AddRange(await FallBackAsync(chunk, request, target, failure, ct));
        }
        return results;
    }

    private async Task<IReadOnlyList<PlaceWeatherResult>> FetchAndSaveAsync(
        IWeatherProvider source, IReadOnlyList<Place> places, WeatherRequest request, JsonFileWeatherCache target, CancellationToken ct)
    {
        DateTimeOffset now = time.GetUtcNow();
        var data = await source.FetchAsync(places, request, ct);
        return places.Zip(data, (place, d) =>
        {
            var fetchedAt = d.FetchedAt ?? now;
            // A failed cache write (disk full, no permission, file locked) must not lose the data just fetched.
            string? cacheError = target.TrySave(place.Id, d.Weather, fetchedAt, source.Info.Id);
            return new PlaceWeatherResult(place.Id, Freshness.Fresh, d.Weather, fetchedAt, cacheError, Provider: source.Info.Id);
        }).ToList();
    }

    // Place by place: ask the backup provider if allowed; if that fails too, use the cache with the ERROR OF THE MAIN PROVIDER.
    private async Task<IReadOnlyList<PlaceWeatherResult>> FallBackAsync(
        IReadOnlyList<Place> places, WeatherRequest request, JsonFileWeatherCache target, Exception primary, CancellationToken ct)
    {
        var results = new List<PlaceWeatherResult>(places.Count);
        bool ask = fallback is not null && ShouldFallBack(primary, ct);
        foreach (var place in places)
        {
            var cached = target.TryLoad(place.Id);
            if (ask)
            {
                try
                {
                    var zoned = place.TimeZone is null ? place with { TimeZone = cached?.Weather.TimeZoneId } : place;
                    var data = (await fallback!.FetchAsync([zoned], request, ct))[0];
                    // The stored copy of the backup provider is older than the data at hand -> keep the data at hand.
                    if (cached is null || data.FetchedAt is not { } at || at > cached.FetchedAt || cached.Provider == fallback.Info.Id)
                    {
                        var fetchedAt = data.FetchedAt ?? time.GetUtcNow();
                        string? cacheError = target.TrySave(place.Id, data.Weather, fetchedAt, fallback.Info.Id);
                        results.Add(new PlaceWeatherResult(place.Id, Freshness.Fresh, data.Weather, fetchedAt, cacheError, Provider: fallback.Info.Id));
                        continue;
                    }
                }
                catch (Exception ex) when (IsFetchFailure(ex, ct))
                {
                    // Really offline: do not try the remaining places.
                    if (ProviderHttp.IsTransient(ex, ct) || ex is ProviderApiException { AffectsEveryPlace: true }) ask = false;
                }
            }
            results.Add(FromCache(cached, place, primary, ct));
        }
        return results;
    }

    private static bool ShouldFallBack(Exception ex, CancellationToken ct) =>
        ProviderHttp.IsTransient(ex, ct) || ex is ProviderApiException { StatusCode: 429 };

    private static PlaceWeatherResult FromCache(CachedWeather? cached, Place place, Exception ex, CancellationToken ct)
    {
        var failure = ex switch
        {
            ProviderApiException { Kind: RejectReason.MissingKey } => RefreshFailure.MissingKey,
            ProviderApiException => RefreshFailure.ApiRejected,
            _ when ProviderHttp.IsTransient(ex, ct) => RefreshFailure.Network,
            _ => RefreshFailure.InvalidResponse,
        };
        var text = (ex as ProviderApiException)?.Text ?? (failure == RefreshFailure.InvalidResponse ? new LocalText("Error.BadData") : null);
        return cached is null
            ? new PlaceWeatherResult(place.Id, Freshness.NoData, null, null, ex.Message, failure, ErrorText: text)
            : new PlaceWeatherResult(place.Id, Freshness.FromCache, cached.Weather, cached.FetchedAt, ex.Message, failure, cached.Provider, text);
    }

    // Cancelled by the caller (cancellationToken): let it throw; timeout/network error/API error/unknown data are handled with the cache.
    // Explicit list (not every Exception is caught) so that programming errors are not swallowed.
    private static bool IsFetchFailure(Exception ex, CancellationToken ct) =>
        ex is ProviderApiException or JsonException or KeyNotFoundException or InvalidOperationException
            or FormatException or IndexOutOfRangeException or ArgumentException
        || ProviderHttp.IsTransient(ex, ct);
}
