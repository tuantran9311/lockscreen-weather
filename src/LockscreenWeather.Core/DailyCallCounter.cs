using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LockscreenWeather.Core;

/// <summary>
/// Ngan sach goi Open-Meteo cua APP (man hinh Thoi tiet), tach khoi ngan sach widget.
/// Moc mem: chi canh bao, KHONG chan.
/// </summary>
public static class AppQuota
{
    /// <summary>Moc mem cua app (luot/ngay). Widget giu moc an toan rieng QuotaEstimate.SafeBudgetPerDay = 240.</summary>
    public const int SoftBudgetPerDay = 100;

    /// <summary>Luot tinh cho 1 request chi tiet: &gt; 10 bien tinh theo phan le (23 bien -> 2,3).</summary>
    public static double CallsPerDetailRequest => Math.Max(1.0, OpenMeteoVariables.Detail.Count / 10.0);
}

/// <summary>
/// Dem luot goi that cua app trong ngay (theo ngay cua mui gio may) vao 1 file JSON nho
/// (LocalState/app-calls.json). Sang ngay moi -> 0. File hong / khong doc duoc -> 0, khong nem.
/// Ghi nguyen tu (file tam roi doi ten). Chi app quan ly ghi file nay (1 tien trinh).
/// </summary>
public sealed class DailyCallCounter(string path, TimeProvider time, TimeZoneInfo? zone = null)
{
    private readonly TimeZoneInfo _zone = zone ?? TimeZoneInfo.Local;

    private string TodayKey() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), _zone).DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>So luot da dem hom nay.</summary>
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
    /// Cong them luot; tra tong hom nay. Ghi loi -> van tra tong, khong nem.
    /// Don vi dem: MOI request HTTP that gui toi Open-Meteo (ke ca lan thu lai ben trong WeatherService va request
    /// bi 4xx/5xx), moi request = AppQuota.CallsPerDetailRequest. App dem o tang HTTP (handler), khong dem theo lan goi
    /// FetchDetailAsync, de khong dem thieu khi co retry.
    /// </summary>
    public double Add(double calls)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(calls);
        string key = TodayKey(); // tinh 1 lan: qua nua dem giua doc va ghi khong ghi tong hom qua vao ngay moi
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
