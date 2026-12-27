using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LockscreenWeather.Core;

/// <summary>
/// Budget of Open-Meteo calls of the APP (Weather screen), separate from the widget budget.
/// Soft limit: warns only, does NOT block.
/// </summary>
public static class AppQuota
{
    /// <summary>Soft limit of the app (calls/day). The widget keeps its own safe level QuotaEstimate.SafeBudgetPerDay = 240.</summary>
    public const int SoftBudgetPerDay = 100;

    /// <summary>Calls counted for 1 detail request: &gt; 10 variables count fractionally (23 variables -> 2.3).</summary>
    public static double CallsPerDetailRequest => Math.Max(1.0, OpenMeteoVariables.Detail.Count / 10.0);
}

/// <summary>
/// Counts the real calls of the app per day (day in the time zone of the PC) in 1 small JSON file
/// (LocalState/app-calls.json). New day -> 0. File broken / unreadable -> 0, does not throw.
/// Atomic write (temporary file, then rename). Only the management app writes this file (1 process).
/// </summary>
public sealed class DailyCallCounter(string path, TimeProvider time, TimeZoneInfo? zone = null)
{
    private readonly TimeZoneInfo _zone = zone ?? TimeZoneInfo.Local;

    private string TodayKey() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), _zone).DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Calls counted today.</summary>
    public double Today() => Read(TodayKey());

    private double Read(string key)
    {
        try
        {
            var node = JsonNode.Parse(File.ReadAllText(path));
            return (string?)node?["date"] == key && node?["calls"] is JsonValue v && v.TryGetValue(out double calls) && calls >= 0
                ? calls
                : 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or FormatException)
        {
            return 0;
        }
    }

    /// <summary>
    /// Adds calls; returns today's total. Write error -> still returns the total, does not throw.
    /// What is counted: EVERY real HTTP request sent to Open-Meteo (including the retry inside WeatherService and requests
    /// answered with 4xx/5xx), each request = AppQuota.CallsPerDetailRequest. The app counts at the HTTP layer (handler), not per call of
    /// FetchDetailAsync, so that retries are not missed.
    /// </summary>
    public double Add(double calls)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(calls);
        string key = TodayKey(); // computed once: crossing midnight between read and write does not put yesterday's total into the new day
        double total = Math.Round(Read(key) + calls, 2);
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, new JsonObject { ["date"] = key, ["calls"] = total }.ToJsonString());
            File.Move(tmp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
        return total;
    }

    public bool AboveSoftBudget => Today() > AppQuota.SoftBudgetPerDay;
}
