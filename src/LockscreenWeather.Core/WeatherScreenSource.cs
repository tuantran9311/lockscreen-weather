namespace LockscreenWeather.Core;

/// <summary>
/// Chooses the data for the Weather screen. Pure: only READS caches, does not write.
/// </summary>
public static class WeatherScreenSource
{
    /// <summary>
    /// Shown at once when opening / changing the place: detail cache (LocalState/cache-detail) -> if there is none, the widget cache
    /// of the provider (LocalState/cache, READ ONLY - the app never writes there) -> if there is nothing, NoData.
    /// </summary>
    public static PlaceWeatherResult Initial(string placeId, JsonFileWeatherCache detailCache, JsonFileWeatherCache widgetCache)
    {
        var detail = PlaceWeatherResult.FromStoredCache(placeId, detailCache);
        return detail.Weather is not null ? detail : PlaceWeatherResult.FromStoredCache(placeId, widgetCache);
    }

    /// <summary>
    /// After 1 FetchDetailAsync. Data available (Fresh, or FromCache from the detail cache) -> use that result.
    /// Failed without a detail cache (NoData) -> KEEP the data on screen (e.g. from the widget cache), marked FromCache
    /// with the error of this fetch -> the screen shows the InfoBar "Offline / Data error · data HH:mm" and does NOT go blank
    /// Nothing to keep -> NoData with the error.
    /// </summary>
    public static PlaceWeatherResult AfterFetch(PlaceWeatherResult fetched, PlaceWeatherResult shown)
    {
        if (fetched.Weather is not null || shown.Weather is null) return fetched;
        return shown with { Freshness = Freshness.FromCache, Error = fetched.Error, Failure = fetched.Failure, ErrorText = fetched.ErrorText };
    }
}
