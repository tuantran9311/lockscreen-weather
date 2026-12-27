using System.Text.Json;

namespace LockscreenWeather.Core;

/// <summary>
/// Phan chung cua moi nha cung cap: cache, phan loai loi, du phong. Nha cu the nam sau IWeatherProvider.
/// fallback chi duoc hoi khi provider chinh loi mang/timeout/5xx hoac 429 (ShouldFallBack).
/// </summary>
public sealed class WeatherService(IWeatherProvider provider, IWeatherProvider? fallback, JsonFileWeatherCache cache, TimeProvider time)
{
    /// <summary>Open-Meteo, khong du phong.</summary>
    public WeatherService(HttpClient http, JsonFileWeatherCache cache, TimeProvider time)
        : this(new OpenMeteoProvider(http), null, cache, time) { }

    /// <summary>Tran tong widget tren lock screen = so dia diem toi da.</summary>
    public const int MaxPlaces = 4;

    public const int DetailForecastDays = 10;
    public const int DetailForecastHours = 24;

    /// <summary>
    /// Luon tra dung 1 ket qua cho moi dia diem, cung thu tu. Loi mang/API khong nem ra ngoai:
    /// dia diem co cache -> FromCache, chua co cache -> NoData; Failure cho biet loai loi.
    /// metrics: hop cac thong so dang bat cua moi dia diem -> quyet dinh danh sach bien xin API.
    /// </summary>
    public async Task<IReadOnlyList<PlaceWeatherResult>> RefreshAsync(
        IReadOnlyList<Place> places, IReadOnlyCollection<Metric> metrics, CancellationToken cancellationToken = default)
    {
        if (places.Count == 0) return [];
        ArgumentOutOfRangeException.ThrowIfGreaterThan(places.Count, MaxPlaces, nameof(places));

        return await FetchIntoAsync(places, new WeatherRequest(FetchKind.Card, metrics), cache, cancellationToken);
    }

    /// <summary>
    /// Man hinh Thoi tiet cua app: 1 dia diem, them du bao gio. Ghi vao detailCache do nguoi goi truyen
    /// (LocalState/cache-detail), KHONG ghi cache widget cua provider. Loi xu ly giong RefreshAsync.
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
        Exception? stop = null; // loi chung cho moi dia diem (mang, key, han muc) -> khong hoi tiep, khong ton luot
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
            // Ghi cache hong (day dia, mat quyen, file bi khoa) khong duoc lam mat du lieu vua lay.
            string? cacheError = target.TrySave(place.Id, d.Weather, fetchedAt, source.Info.Id);
            return new PlaceWeatherResult(place.Id, Freshness.Fresh, d.Weather, fetchedAt, cacheError, Provider: source.Info.Id);
        }).ToList();
    }

    // Tung dia diem: hoi nha du phong neu duoc phep, khong duoc nua thi dung cache voi LOI CUA NHA CHINH.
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
                    // Ban luu cua nha du phong cu hon du lieu dang co -> giu du lieu dang co.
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
                    // Mat mang that su: khong thu tiep cho cac dia diem con lai.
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

    // Huy do nguoi goi (cancellationToken) thi de nem ra; timeout/loi mang/loi API/du lieu la thi xu ly bang cache.
    // Danh sach tuong minh (khong bat moi Exception) de loi lap trinh khong bi nuot.
    private static bool IsFetchFailure(Exception ex, CancellationToken ct) =>
        ex is ProviderApiException or JsonException or KeyNotFoundException or InvalidOperationException
            or FormatException or IndexOutOfRangeException or ArgumentException
        || ProviderHttp.IsTransient(ex, ct);
}
