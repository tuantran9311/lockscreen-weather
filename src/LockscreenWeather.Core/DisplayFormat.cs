using System.Globalization;

namespace LockscreenWeather.Core;

/// <summary>
/// Formatting functions shared by the lock screen card (CardFormatter) and the Weather screen (WeatherScreenModel).
/// </summary>
internal static class DisplayFormat
{
    /// <summary>Source temperature in °C -> "5°" in the chosen unit (rounded away from 0).</summary>
    public static string Degrees(double celsius, TemperatureUnit unit) => $"{Round(Convert(celsius, unit))}°";

    public static double Convert(double celsius, TemperatureUnit unit) =>
        unit == TemperatureUnit.Fahrenheit ? celsius * 9 / 5 + 32 : celsius;

    public static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    /// <summary>"HH:mm" of a time that is ALREADY in the time zone of the place.</summary>
    public static string Clock(DateTimeOffset local) => local.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>8 directions, 45° each, 0° = North.</summary>
    public static string Compass(int degrees, UiLanguage language) =>
        Strings.List(language, "Card.Compass")[(int)Math.Round(((degrees % 360) + 360) % 360 / 45.0, MidpointRounding.AwayFromZero) % 8];

    public static double ConvertWind(double kmh, WindUnit unit) => unit switch
    {
        WindUnit.MetersPerSecond => kmh / 3.6,
        WindUnit.MilesPerHour => kmh / 1.609344,
        _ => kmh,
    };

    public static string Wind(double kmh, WindUnit unit, UiLanguage language) => $"{Round(ConvertWind(kmh, unit))} {Unit(unit, language)}";

    public static string Pressure(double hPa, PressureUnit unit, UiLanguage language) => (unit switch
    {
        PressureUnit.InchOfMercury => (hPa / 33.8638867).ToString("0.00", language.Info().Culture),
        PressureUnit.MillimeterOfMercury => Round(hPa / 1.33322387).ToString(CultureInfo.InvariantCulture),
        _ => Round(hPa).ToString(CultureInfo.InvariantCulture),
    }) + " " + Unit(unit, language);

    // Below 1 km: meters; below 10: 1 decimal; otherwise: integer. The range is chosen AFTER rounding (999.6 m -> "1 km", 9,960 m -> "10 km").
    public static string Distance(double meters, DistanceUnit unit, UiLanguage language)
    {
        if (unit == DistanceUnit.Kilometers && Round(meters) < 1_000) return $"{Round(meters)} {Strings.Get(language, "Unit.Meters")}";
        double value = meters / (unit == DistanceUnit.Miles ? 1609.344 : 1000);
        double tenths = Math.Round(value * 10, MidpointRounding.AwayFromZero);
        string number = tenths >= 100 ? Round(value).ToString(CultureInfo.InvariantCulture) : (tenths / 10).ToString("0.#", language.Info().Culture);
        return $"{number} {Unit(unit, language)}";
    }

    private static string Unit(Enum unit, UiLanguage language) => Strings.Get(language, "Unit." + unit);
}
