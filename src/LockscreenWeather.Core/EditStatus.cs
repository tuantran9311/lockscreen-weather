namespace LockscreenWeather.Core;

/// <summary>Compact status line of the EDIT WIDGETS screen. Warns only, does not block.</summary>
public static class EditStatus
{
    /// <param name="pinned">null = WidgetManager could not be read.</param>
    public static string Summary(UiLanguage language, int places, int? pinned, int widgetCallsPerDay, double appCallsToday) =>
        Strings.Get(language, "Edit.Summary", places, WeatherService.MaxPlaces,
            pinned is { } n ? Strings.Get(language, "Edit.Pinned", n) : Strings.Get(language, "Edit.PinnedUnknown"),
            widgetCallsPerDay, appCallsToday.ToString("0.#", language.Info().Culture));
}
