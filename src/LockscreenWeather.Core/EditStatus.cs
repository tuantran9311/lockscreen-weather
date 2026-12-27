namespace LockscreenWeather.Core;

/// <summary>Dong trang thai gon cua man hinh CHINH SUA WIDGET. Chi canh bao, khong chan.</summary>
public static class EditStatus
{
    /// <param name="pinned">null = khong doc duoc WidgetManager.</param>
    public static string Summary(UiLanguage language, int places, int? pinned, int widgetCallsPerDay, double appCallsToday) =>
        Strings.Get(language, "Edit.Summary", places, WeatherService.MaxPlaces,
            pinned is { } n ? Strings.Get(language, "Edit.Pinned", n) : Strings.Get(language, "Edit.PinnedUnknown"),
            widgetCallsPerDay, appCallsToday.ToString("0.#", language.Info().Culture));
}
