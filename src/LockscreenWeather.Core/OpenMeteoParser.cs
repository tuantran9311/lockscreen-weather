using System.Text.Json;

namespace LockscreenWeather.Core;

/// <summary>
/// Reads an Open-Meteo response (timeformat=unixtime) into a WeatherSnapshot in the time zone of the place.
/// Tolerates errors field by field: optional field null/missing/wrong type -> null, only that field is dropped.
/// Missing required field (time zone, observation time, temperature, weather code) -> JsonException -> the layer above uses the cache.
/// </summary>
internal static class OpenMeteoParser
{
    public static string ReadErrorReason(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("reason", out var reason) && reason.ValueKind == JsonValueKind.String)
                return reason.GetString()!;
        }
        catch (JsonException)
        {
        }
        return "no readable reason";
    }

    public static WeatherSnapshot ParseLocation(JsonElement location)
    {
        string tzId = RequiredString(location, "timezone");
        int offset = (int)Required(location, "utc_offset_seconds");
        var zone = new PlaceZone(tzId, offset);

        if (!location.TryGetProperty("current", out var c) || c.ValueKind != JsonValueKind.Object)
            throw new JsonException("Missing required block 'current'.");
        var current = new CurrentConditions(
            zone.FromUnix((long)Required(c, "time")),
            Required(c, "temperature_2m"),
            OptDouble(c, "apparent_temperature"),
            (int)Math.Round(Required(c, "weather_code"), MidpointRounding.AwayFromZero),
            OptInt(c, "relative_humidity_2m"),
            OptDouble(c, "wind_speed_10m"),
            OptInt(c, "wind_direction_10m"),
            OptDouble(c, "pressure_msl"),
            OptDouble(c, "uv_index"),
            OptInt(c, "is_day") is { } d ? d != 0 : null,
            OptDouble(c, "wind_gusts_10m"),
            OptDouble(c, "dew_point_2m"),
            OptDouble(c, "visibility"));

        var days = new List<DailyForecast>();
        if (TryTimes(location, "daily", out var daily, out var dayTimes))
        {
            for (int i = 0; i < dayTimes.Length; i++)
            {
                if (dayTimes[i] is not { } t) continue;
                days.Add(new DailyForecast(
                    DateOnly.FromDateTime(zone.FromUnix(t).DateTime),
                    OptDoubleAt(daily, "temperature_2m_max", i),
                    OptDoubleAt(daily, "temperature_2m_min", i),
                    OptIntAt(daily, "precipitation_probability_max", i),
                    OptDoubleAt(daily, "sunrise", i) is { } rise ? zone.FromUnix((long)rise) : null,
                    OptDoubleAt(daily, "sunset", i) is { } set ? zone.FromUnix((long)set) : null,
                    OptIntAt(daily, "weather_code", i),
                    OptDoubleAt(daily, "uv_index_max", i)));
            }
        }

        var hourly = new List<HourlyForecast>();
        if (TryTimes(location, "hourly", out var h, out var hourTimes))
        {
            for (int i = 0; i < hourTimes.Length; i++)
            {
                if (hourTimes[i] is not { } t) continue;
                hourly.Add(new HourlyForecast(
                    zone.FromUnix(t),
                    OptDoubleAt(h, "temperature_2m", i),
                    OptIntAt(h, "precipitation_probability", i),
                    OptIntAt(h, "weather_code", i),
                    OptIntAt(h, "is_day", i) is { } day ? day != 0 : null));
            }
        }

        return new WeatherSnapshot(tzId, offset, current, days, hourly);
    }

    private static bool TryTimes(JsonElement location, string block, out JsonElement obj, out long?[] times)
    {
        times = [];
        if (!location.TryGetProperty(block, out obj) || obj.ValueKind != JsonValueKind.Object) return false;
        if (!obj.TryGetProperty("time", out var arr) || arr.ValueKind != JsonValueKind.Array) return false;
        times = arr.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.Number && e.TryGetInt64(out long v) ? v : (long?)null).ToArray();
        return true;
    }

    private static string RequiredString(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(v.GetString())
            ? v.GetString()!
            : throw new JsonException($"Missing required field '{name}'.");

    private static double Required(JsonElement obj, string name) =>
        OptDouble(obj, name) ?? throw new JsonException($"Missing required field '{name}'.");

    private static double? OptDouble(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var v) ? Number(v) : null;

    // Integers sent as decimals (80.4) can still be read: rounded.
    private static int? OptInt(JsonElement obj, string name) =>
        OptDouble(obj, name) is { } d ? (int)Math.Round(d, MidpointRounding.AwayFromZero) : null;

    private static double? OptDoubleAt(JsonElement obj, string name, int i) =>
        obj.TryGetProperty(name, out var arr) && arr.ValueKind == JsonValueKind.Array && i < arr.GetArrayLength()
            ? Number(arr[i])
            : null;

    private static int? OptIntAt(JsonElement obj, string name, int i) =>
        OptDoubleAt(obj, name, i) is { } d ? (int)Math.Round(d, MidpointRounding.AwayFromZero) : null;

    private static double? Number(JsonElement v) =>
        v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out double d) && double.IsFinite(d) ? d : null;
}

/// <summary>Converts a unixtime value to the local time of the place (with DST if the IANA time zone is found).</summary>
internal readonly record struct PlaceZone(string TimeZoneId, int FallbackOffsetSeconds)
{
    public DateTimeOffset FromUnix(long seconds) => ToLocal(DateTimeOffset.FromUnixTimeSeconds(seconds));

    public DateTimeOffset ToLocal(DateTimeOffset instant)
    {
        if (TimeZoneInfo.TryFindSystemTimeZoneById(TimeZoneId, out var tz))
            return TimeZoneInfo.ConvertTime(instant, tz);
        return instant.ToOffset(TimeSpan.FromSeconds(FallbackOffsetSeconds));
    }
}
