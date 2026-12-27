namespace LockscreenWeather.Core;

/// <summary>
/// Chon du lieu cho man hinh Thoi tiet. Thuan: chi DOC cache, khong ghi.
/// </summary>
public static class WeatherScreenSource
{
    /// <summary>
    /// Hien ngay khi mo / chuyen dia diem: cache chi tiet (LocalState/cache-detail) -> neu chua co thi cache widget
    /// cua provider (LocalState/cache, CHI DOC - app khong bao gio ghi vao day) -> khong co gi thi NoData.
    /// </summary>
    public static PlaceWeatherResult Initial(string placeId, JsonFileWeatherCache detailCache, JsonFileWeatherCache widgetCache)
    {
        var detail = PlaceWeatherResult.FromStoredCache(placeId, detailCache);
        return detail.Weather is not null ? detail : PlaceWeatherResult.FromStoredCache(placeId, widgetCache);
    }

    /// <summary>
    /// Sau 1 lan FetchDetailAsync. Co du lieu (Fresh, hoac FromCache tu cache chi tiet) -> dung ket qua do.
    /// That bai ma chua co cache chi tiet (NoData) -> GIU du lieu dang hien (vd. tu cache widget), danh dau FromCache
    /// kem loi cua lan lay nay -> man hinh hien InfoBar "Mất mạng / Lỗi dữ liệu · dữ liệu HH:mm", KHONG xoa trang
    /// Khong co gi de giu -> NoData kem loi.
    /// </summary>
    public static PlaceWeatherResult AfterFetch(PlaceWeatherResult fetched, PlaceWeatherResult shown)
    {
        if (fetched.Weather is not null || shown.Weather is null) return fetched;
        return shown with { Freshness = Freshness.FromCache, Error = fetched.Error, Failure = fetched.Failure, ErrorText = fetched.ErrorText };
    }
}
