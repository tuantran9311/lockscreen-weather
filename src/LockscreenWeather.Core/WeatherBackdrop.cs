namespace LockscreenWeather.Core;

/// <summary>Nhom nen man hinh Thoi tiet. Gia tri moi them o CUOI.</summary>
public enum BackdropGroup { Clear, Clouds, Fog, Rain, Snow, Storm }

/// <summary>Nen da chon: nhom + dem/ngay. Key dung cho log ("quang-ngay", "mua-dem"...).</summary>
public sealed record Backdrop(BackdropGroup Group, bool IsNight)
{
    public string Key => $"{WeatherBackdrop.GroupKey(Group)}-{(IsNight ? "dem" : "ngay")}";

    /// <summary>Moi nhom x ngay/dem (12), thu tu enum, ngay truoc dem.</summary>
    public static IReadOnlyList<Backdrop> All { get; } =
        Enum.GetValues<BackdropGroup>().SelectMany(g => new[] { new Backdrop(g, false), new Backdrop(g, true) }).ToList();
}

/// <summary>
/// nhom nen tu ma WMO + co ngay/dem DA CO trong du lieu dang hien (cache hoac lan lay gan nhat) -
/// khong goi API, khong ton luot. Khong co du lieu / ma la -> null = nen mac dinh cua app.
/// </summary>
public static class WeatherBackdrop
{
    /// <summary>Ranh gioi khop WeatherIcons.ImageFor; ma ngoai bang WMO -> null.</summary>
    public static BackdropGroup? GroupFor(int code) => code switch
    {
        0 or 1 => BackdropGroup.Clear,
        2 or 3 or 18 or 19 => BackdropGroup.Clouds,
        >= 4 and <= 7 or 10 or 45 or 48 => BackdropGroup.Fog,
        >= 51 and <= 57 or >= 61 and <= 67 or >= 80 and <= 82 => BackdropGroup.Rain,
        38 or 68 or 69 or >= 71 and <= 77 or 79 or 85 or 86 => BackdropGroup.Snow,
        >= 95 and <= 99 => BackdropGroup.Storm,
        _ => null,
    };

    /// <summary>
    /// Ngay/dem theo DIA DIEM: (1) is_day cua Open-Meteo; (2) null -> so moc quan trac voi mat troi moc/lan cua DUNG
    /// ngay do (gio dia diem, khong muon ngay khac); (3) van khong biet -> ngay.
    /// </summary>
    public static Backdrop? For(PlaceWeatherResult? result)
    {
        if (result?.Weather is not { } w || GroupFor(w.Current.WeatherCode) is not { } group) return null;
        return new Backdrop(group, IsNight(w));
    }

    /// <summary>
    /// Dem/ngay cua dia diem (cung quy tac voi nen). Man hinh dung ham nay cho icon khoi hien tai, de icon va nen
    /// khong lech khi is_day null.
    /// </summary>
    public static bool IsNight(WeatherSnapshot w)
    {
        var c = w.Current;
        if (c.IsDay is { } isDay) return !isDay;
        var date = DateOnly.FromDateTime(c.ObservedAt.DateTime);
        if (w.Days.FirstOrDefault(d => d.Date == date) is { Sunrise: { } rise, Sunset: { } set } && set > rise)
            return c.ObservedAt < rise || c.ObservedAt >= set; // ngay = [moc, lan)
        return false;
    }

    /// <summary>
    /// Ngay/dem cho icon khoi hien tai: co du lieu dia diem -> cung quy tac voi nen (IsNight); khong -> co cua model.
    /// </summary>
    public static bool? IconIsDay(WeatherSnapshot? weather, bool? fallback) => weather is null ? fallback : !IsNight(weather);

    internal static string GroupKey(BackdropGroup group) => group switch
    {
        BackdropGroup.Clear => "quang",
        BackdropGroup.Clouds => "may",
        BackdropGroup.Fog => "suong-mu",
        BackdropGroup.Rain => "mua",
        BackdropGroup.Snow => "tuyet",
        BackdropGroup.Storm => "dong",
        _ => throw new ArgumentOutOfRangeException(nameof(group)),
    };
}
