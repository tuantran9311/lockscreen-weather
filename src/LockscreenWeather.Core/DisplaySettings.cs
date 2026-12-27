using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace LockscreenWeather.Core;

// Ten gia tri = khoa chuoi "Unit.*" va gia tri trong config.json.
public enum WindUnit { KilometersPerHour, MetersPerSecond, MilesPerHour }
public enum PressureUnit { Hectopascal, InchOfMercury, MillimeterOfMercury }
public enum DistanceUnit { Kilometers, Miles }

public sealed record UnitSettings(
    TemperatureUnit Temperature = TemperatureUnit.Celsius,
    WindUnit Wind = WindUnit.KilometersPerHour,
    PressureUnit Pressure = PressureUnit.Hectopascal,
    DistanceUnit Distance = DistanceUnit.Kilometers)
{
    /// <summary>Don vi cua the truoc schema v3.</summary>
    public static UnitSettings Metric { get; } = new();

    /// <param name="region">Ma vung 2 chu cua Windows (ISO 3166).</param>
    public static UnitSettings ForRegion(string? region) => region?.ToUpperInvariant() switch
    {
        "US" or "PR" or "GU" or "VI" or "AS" or "MP" or "LR" or "BS" or "BZ" or "KY" or "PW" or "FM" or "MH" =>
            new(TemperatureUnit.Fahrenheit, WindUnit.MilesPerHour, PressureUnit.InchOfMercury, DistanceUnit.Miles),
        "GB" => new(Wind: WindUnit.MilesPerHour, Distance: DistanceUnit.Miles),
        "RU" => new(Wind: WindUnit.MetersPerSecond, Pressure: PressureUnit.MillimeterOfMercury),
        "JP" or "KR" or "SE" or "NO" or "FI" or "DK" => new(Wind: WindUnit.MetersPerSecond),
        _ => Metric,
    };
}

/// <summary>Ngon ngu + don vi da chot de hien 1 man hinh / 1 the.</summary>
public sealed record DisplaySettings(UiLanguage Language, UnitSettings Units)
{
    /// <summary>Theo ngon ngu hien thi va vung cua Windows: dung cho muc nguoi dung chua chon.</summary>
    [SupportedOSPlatform("windows")]
    public static DisplaySettings FromWindows() => new(Languages.Match(PreferredLanguages()), UnitSettings.ForRegion(Region()));

    [SupportedOSPlatform("windows")]
    private static string[] PreferredLanguages()
    {
        const uint byName = 8; // MUI_LANGUAGE_NAME
        uint length = 0;
        if (!GetUserPreferredUILanguages(byName, out _, null, ref length) || length == 0) return [];
        var buffer = new char[length];
        return GetUserPreferredUILanguages(byName, out _, buffer, ref length)
            ? new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries) : [];
    }

    [SupportedOSPlatform("windows")]
    private static string? Region()
    {
        var buffer = new char[16];
        int length = GetUserDefaultGeoName(buffer, buffer.Length); // gom ky tu 0 cuoi
        return length > 1 ? new string(buffer, 0, length - 1) : null;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetUserPreferredUILanguages(uint flags, out uint count, [Out] char[]? names, ref uint length);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetUserDefaultGeoName([Out] char[] name, int length);
}
