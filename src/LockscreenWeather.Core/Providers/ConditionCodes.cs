namespace LockscreenWeather.Core;

/// <summary>
/// Codes / icon names of each provider -> internal WMO code (WeatherCodes table). Unknown code -> Unknown ("Unknown", default backdrop), no guessing.
/// </summary>
internal static class ConditionCodes
{
    public const int Unknown = -1;

    /// <summary>symbol_code of MET, e.g. "partlycloudy_night", "heavyrainandthunder".</summary>
    public static int FromMet(string? symbol)
    {
        string s = (symbol ?? "").Split('_')[0];
        if (s.EndsWith("andthunder", StringComparison.Ordinal)) return 95;
        return s switch
        {
            "clearsky" => 0, "fair" => 1, "partlycloudy" => 2, "cloudy" => 3, "fog" => 45,
            "lightrain" => 61, "rain" => 63, "heavyrain" => 65,
            "lightrainshowers" => 80, "rainshowers" => 81, "heavyrainshowers" => 82,
            "lightsleet" or "lightsleetshowers" => 68,
            "sleet" or "heavysleet" or "sleetshowers" or "heavysleetshowers" => 69,
            "lightsnow" => 71, "snow" => 73, "heavysnow" => 75,
            "lightsnowshowers" or "snowshowers" => 85, "heavysnowshowers" => 86,
            _ => Unknown,
        };
    }

    // https://www.weatherapi.com/docs/weather_conditions.json
    public static int FromWeatherApi(int? code) => code switch
    {
        1000 => 0, 1003 => 2, 1006 or 1009 => 3,
        1012 or 1039 or 1042 => 5, 1015 or 1045 or 1048 => 6, 1018 or 1021 or 1024 or 1027 => 7, 1030 => 10, 1033 or 1036 => 4,
        1063 or 1180 or 1183 => 61, 1186 or 1189 => 63, 1192 or 1195 => 65,
        1066 or 1210 or 1213 => 71, 1216 or 1219 => 73, 1222 or 1225 or 1117 => 75, 1114 => 38,
        1069 or 1204 or 1249 => 68, 1207 or 1252 => 69,
        1072 or 1168 => 56, 1171 => 57, 1198 => 66, 1201 => 67,
        1135 => 45, 1147 => 48, 1150 or 1153 => 51,
        1237 or 1261 or 1264 => 79,
        1240 => 80, 1243 => 81, 1246 => 82, 1255 => 85, 1258 => 86,
        1087 or 1273 or 1276 or 1279 or 1282 => 95,
        _ => Unknown,
    };

    // https://openweathermap.org/weather-conditions
    public static int FromOpenWeather(int? id) => id switch
    {
        202 or 212 or 232 => 97, 200 or 201 or 210 or 211 or 221 or 230 or 231 => 95,
        300 or 310 => 51, 301 or 311 or 313 or 321 => 53, 302 or 312 or 314 => 55,
        500 => 61, 501 => 63, 502 or 503 or 504 => 65, 511 => 66, 520 => 80, 521 or 531 => 81, 522 => 82,
        600 => 71, 601 => 73, 602 => 75, 612 or 615 => 68, 611 or 613 or 616 => 69, 620 or 621 => 85, 622 => 86,
        701 => 10, 711 => 4, 721 => 5, 731 or 761 => 6, 751 => 7, 741 => 45, 771 => 18, 781 => 19,
        800 => 0, 801 => 1, 802 => 2, 803 or 804 => 3,
        _ => Unknown,
    };

    // https://docs.tomorrow.io/reference/data-layers-weather-codes
    public static int FromTomorrow(int? code) => code switch
    {
        1000 => 0, 1100 => 1, 1101 => 2, 1102 or 1001 => 3, 2000 => 45, 2100 => 10,
        4000 => 53, 4200 => 61, 4001 => 63, 4201 => 65,
        5001 or 5100 => 71, 5000 => 73, 5101 => 75,
        6000 or 6200 => 56, 6001 => 66, 6201 => 67, 7000 or 7101 or 7102 => 79, 8000 => 95,
        _ => Unknown,
    };

    /// <summary>
    /// Icon names of Visual Crossing (icons2) and Pirate Weather. "rain"/"showers" do not tell the intensity -> mm/h is checked if available.
    /// "wind" does not tell what the sky looks like -> cloud cover (%) is checked if available, with the same 20/90% thresholds as Visual Crossing.
    /// </summary>
    public static int FromIcon(string? icon, double? rainMmPerHour, double? cloudPercent)
    {
        string s = icon ?? "";
        foreach (var suffix in new[] { "-day", "-night" })
            if (s.EndsWith(suffix, StringComparison.Ordinal)) s = s[..^suffix.Length];
        return s switch
        {
            "clear" => 0, "mostly-clear" => 1, "partly-cloudy" => 2, "mostly-cloudy" or "cloudy" => 3,
            "fog" => 45, "mist" => 10, "haze" => 5, "smoke" => 4,
            "rain" => rainMmPerHour switch { null => 63, < 2.5 => 61, < 7.6 => 63, _ => 65 },
            "showers" => rainMmPerHour switch { null or < 2.5 => 80, < 7.6 => 81, _ => 82 },
            "drizzle" => 53, "light-rain" => 61, "heavy-rain" => 65,
            "snow" => 73, "light-snow" or "flurries" => 71, "heavy-snow" => 75, "snow-showers" => 85,
            "sleet" or "heavy-sleet" => 69, "light-sleet" or "very-light-sleet" => 68, "hail" => 79,
            "thunder-rain" or "thunder-showers" or "thunderstorm" => 95, "tornado" => 19,
            "wind" or "breezy" or "dangerous-wind" => cloudPercent switch { null => Unknown, < 20 => 0, <= 90 => 2, _ => 3 },
            _ => Unknown,
        };
    }

    /// <summary>Icon suffix -day / -night; none -> null.</summary>
    public static bool? IsDayFromSuffix(string? icon) =>
        icon is null ? null
        : icon.EndsWith("day", StringComparison.Ordinal) ? true
        : icon.EndsWith("night", StringComparison.Ordinal) ? false : null;
}
