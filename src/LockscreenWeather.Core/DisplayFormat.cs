using System.Globalization;

namespace LockscreenWeather.Core;

/// <summary>
/// Ham dinh dang dung chung giua the lock screen (CardFormatter) va man hinh Thoi tiet (WeatherScreenModel).
/// </summary>
internal static class DisplayFormat
{
    /// <summary>Nhiet do goc °C -> "5°" theo don vi (lam tron xa 0).</summary>
    public static string Degrees(double celsius, TemperatureUnit unit) => $"{Round(Convert(celsius, unit))}°";

    public static double Convert(double celsius, TemperatureUnit unit) =>
        unit == TemperatureUnit.Fahrenheit ? celsius * 9 / 5 + 32 : celsius;

    public static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    /// <summary>"HH:mm" cua moc gio DA o mui gio dia diem.</summary>
    public static string Clock(DateTimeOffset local) => local.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>8 huong, moi huong 45°, 0° = Bac.</summary>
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

    // Duoi 1 km: met; duoi 10: 1 so le; con lai: so nguyen. Chon khoang SAU khi lam tron (999,6 m -> "1 km", 9.960 m -> "10 km").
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
