namespace LockscreenWeather.Core;

/// <summary>Backdrop groups of the Weather screen. Add new values at the END.</summary>
public enum BackdropGroup { Clear, Clouds, Fog, Rain, Snow, Storm }

/// <summary>Chosen backdrop: group + night/day. Key is used for the log ("quang-ngay", "mua-dem"...).</summary>
public sealed record Backdrop(BackdropGroup Group, bool IsNight)
{
    public string Key => $"{WeatherBackdrop.GroupKey(Group)}-{(IsNight ? "dem" : "ngay")}";

    /// <summary>Every group x day/night (12), enum order, day before night.</summary>
    public static IReadOnlyList<Backdrop> All { get; } =
        Enum.GetValues<BackdropGroup>().SelectMany(g => new[] { new Backdrop(g, false), new Backdrop(g, true) }).ToList();
}

/// <summary>
/// backdrop group from the WMO code + day/night flag that are ALREADY in the data on screen (cache or last fetch) -
/// no API call, no quota used. No data / unknown code -> null = default backdrop of the app.
/// </summary>
public static class WeatherBackdrop
{
    /// <summary>Boundaries match WeatherIcons.ImageFor; a code outside the WMO table -> null.</summary>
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
    /// Day/night at the PLACE: (1) is_day of Open-Meteo; (2) null -> compare the observation time with sunrise/sunset of THAT
    /// day (time of the place, no other day is borrowed); (3) still unknown -> day.
    /// </summary>
    public static Backdrop? For(PlaceWeatherResult? result)
    {
        if (result?.Weather is not { } w || GroupFor(w.Current.WeatherCode) is not { } group) return null;
        return new Backdrop(group, IsNight(w));
    }

    /// <summary>
    /// Night/day at the place (same rule as the backdrop). The screen uses this function for the icon of the current block, so that icon and backdrop
    /// agree when is_day is null.
    /// </summary>
    public static bool IsNight(WeatherSnapshot w)
    {
        var c = w.Current;
        if (c.IsDay is { } isDay) return !isDay;
        var date = DateOnly.FromDateTime(c.ObservedAt.DateTime);
        if (w.Days.FirstOrDefault(d => d.Date == date) is { Sunrise: { } rise, Sunset: { } set } && set > rise)
            return c.ObservedAt < rise || c.ObservedAt >= set; // day = [sunrise, sunset)
        return false;
    }

    /// <summary>
    /// Day/night for the icon of the current block: place data available -> same rule as the backdrop (IsNight); otherwise -> flag of the model.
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
