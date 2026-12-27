using System.Text.Json;
using System.Text.Json.Nodes;

namespace LockscreenWeather.Core;

/// <summary>
/// Icon trang thai theo ma WMO + ngay/dem: anh PNG Fluent Emoji 3D cua Microsoft (MIT, xem Icons/LICENSE-fluentui-emoji.txt),
/// nhung vao the duoi dang data URI - host Widgets la tien trinh khac, khong doc duoc ms-appx:/// cua goi nay.
/// </summary>
public static class WeatherIcons
{
    public static string ImageFor(int code, bool? isDay)
    {
        bool night = isDay == false;
        return code switch
        {
            0 => night ? "crescent_moon" : "sun",
            1 => night ? "crescent_moon" : "sun_behind_small_cloud",
            2 => night ? "cloud" : "sun_behind_cloud",
            3 or 18 or 19 => "cloud",
            >= 4 and <= 7 or 10 or 45 or 48 => "fog",
            >= 51 and <= 67 => "cloud_with_rain",
            38 or 68 or 69 or >= 71 and <= 77 or 79 => "cloud_with_snow",
            >= 80 and <= 82 => night ? "cloud_with_rain" : "sun_behind_rain_cloud",
            85 or 86 => "cloud_with_snow",
            >= 95 and <= 99 => "cloud_with_lightning_and_rain",
            _ => "thermometer",
        };
    }

    private static readonly System.Reflection.Assembly Assembly = typeof(WeatherIcons).Assembly;
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Cache = new();

    public static IReadOnlyList<string> AllImages { get; } =
        Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith("Icons.", StringComparison.Ordinal) && n.EndsWith(".png", StringComparison.Ordinal))
            .Select(n => n["Icons.".Length..^".png".Length])
            .Order(StringComparer.Ordinal)
            .ToList();

    /// <summary>Byte PNG cua icon. Ten khong co -&gt; ArgumentException.</summary>
    public static byte[] PngBytes(string name)
    {
        using var stream = Assembly.GetManifestResourceStream($"Icons.{name}.png")
            ?? throw new ArgumentException($"No icon '{name}'.", nameof(name));
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    public static string DataUri(string name) => Cache.GetOrAdd(name, n => "data:image/png;base64," + Convert.ToBase64String(PngBytes(n)));
}

/// <summary>
/// SmallCard -> JSON Adaptive Card 1.5 cho host Widgets.
/// Bo cuc: than the CHI 1 HANG:
///   [anh icon 64px] [so to + "°C" nho]  |  cot phai can phai: trang thai (trang, dam, co thuong) / Cao·Thap / Mua / moc du lieu
///   (dong "Cap nhat" vao cot phai de danh chieu cao cho icon + nhiet do).
///   dong DAU cot phai = ten dia diem (Small, dam) - nhieu instance dung chung DisplayName "Thoi tiet" o thanh tieu de host.
/// Anh xa style:
///   nhiet do 28px Semibold        -&gt; TextRun ExtraLarge Bolder + "°C" Small
///   icon                          -&gt; Image 64x64 px (PNG Fluent Emoji 3D 96px, data URI)
///   chu trang thai                -&gt; Default, Bolder, can phai
///   dong phu 12px, opacity 80%    -&gt; Small, isSubtle, can phai
///   "Cu" ho phach #FFB900         -&gt; color Warning   (Adaptive Card khong nhan ma mau hex)
///   loi/mat mang do nhat #FF99A4  -&gt; color Attention
/// Khong dat nen / style / bong: de host ve.
/// </summary>
public static class WidgetCard
{
    /// <param name="appearance">
    /// Ngoai hinh; null = mac dinh = JSON giong tung byte ban chua co num ngoai hinh.
    /// Ap cho so nhiet do + dong trang thai; the huong dan (NoData / o chua co dia diem) bo qua nui.
    /// </param>
    /// <param name="language">
    /// Ghi "lang" cua the. Do tren lock screen that: host KHONG chon phong theo "lang", kieu chu Han theo ngon ngu cua Windows. Tieng Viet va tieng Anh khong ghi: JSON giong tung byte ban cu.
    /// </param>
    public static string ToAdaptiveCardJson(SmallCard card, CardAppearance? appearance = null, UiLanguage? language = null)
    {
        var body = new JsonArray();

        if (card.State == CardState.NoData)
        {
            if (card.Title.Length > 0) body.Add(NameLine(card.Title));
            body.Add(Line(card.FreshnessText ?? "", size: "Small", subtle: true, wrap: true, spacing: card.Title.Length > 0 ? "None" : null));
        }
        else
        {
            body.Add(MainRow(card, appearance ?? CardAppearance.Default));
        }

        var root = new JsonObject
        {
            ["type"] = "AdaptiveCard",
            ["$schema"] = "http://adaptivecards.io/schemas/adaptive-card.json",
            ["version"] = "1.5",
            ["body"] = body,
        };
        if (language is { } l and not (UiLanguage.Vietnamese or UiLanguage.English)) root["lang"] = l.Info().Code;
        return root.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    private static JsonObject MainRow(SmallCard card, CardAppearance look)
    {
        string? color = look.AdaptiveColor;
        var columns = new JsonArray();
        if (card.WeatherCode is { } code)
        {
            var icon = new JsonObject
            {
                ["type"] = "Image",
                ["url"] = WeatherIcons.DataUri(WeatherIcons.ImageFor(code, card.IsDay)),
                ["width"] = "64px",
                ["height"] = "64px",
            };
            if (card.Condition is not null) icon["altText"] = Literal(card.Condition);
            columns.Add(Column("auto", icon));
        }
        if (card.Temperature is not null)
            columns.Add(Column("auto", Temperature(card.Temperature, look.TemperatureSize, look.Bold, color)));

        var right = new List<JsonObject>();
        if (card.Title.Length > 0)
            right.Add(NameLine(card.Title));
        if (card.Condition is not null)
            right.Add(Line(card.Condition, size: look.ConditionSize, bolder: look.Bold, color: color, spacing: right.Count == 0 ? null : "None"));
        foreach (var detail in card.Details)
            right.Add(Line(detail, size: "Small", subtle: true, spacing: "None"));
        if (card.FreshnessText is not null)
        {
            // Mau canh bao cua dong moc du lieu: KHONG lay tu nui ngoai hinh.
            string? alert = card.State switch
            {
                CardState.Stale => "Warning",
                CardState.Offline or CardState.DataError or CardState.AppError => "Attention",
                _ => null,
            };
            right.Add(Line(card.FreshnessText, size: "Small", subtle: alert is null, color: alert, spacing: "None"));
        }
        foreach (var line in right) line["horizontalAlignment"] = "Right";
        if (right.Count > 0)
            columns.Add(Column("stretch", [.. right]));

        return new JsonObject { ["type"] = "ColumnSet", ["columns"] = columns };
    }

    private static JsonObject NameLine(string name) => Line(name, size: "Small", bolder: true, spacing: null);

    // "5°C" -> so to + don vi nho (nhu widget Weather cua Windows). Khong tach duoc thi hien nguyen chuoi.
    // Mau ap cho ca so lan "°C"; co + dam chi ap cho so ("°C" von Small, khong dam).
    private static JsonObject Temperature(string text, string numberSize, bool bolder, string? color)
    {
        var m = System.Text.RegularExpressions.Regex.Match(text, @"^(-?\d+)(°[CF])$");
        var inlines = m.Success
            ? new JsonArray { Run(m.Groups[1].Value, numberSize, bolder, color), Run(m.Groups[2].Value, "Small", bolder: false, color) }
            : new JsonArray { Run(text, numberSize, bolder, color) };
        return new JsonObject { ["type"] = "RichTextBlock", ["inlines"] = inlines };
    }

    private static JsonObject Run(string text, string size, bool bolder, string? color)
    {
        var run = new JsonObject { ["type"] = "TextRun", ["text"] = Literal(text), ["size"] = size };
        if (bolder) run["weight"] = "Bolder";
        if (color is not null) run["color"] = color;
        return run;
    }

    private static JsonObject Column(string width, params JsonObject[] items) => new()
    {
        ["type"] = "Column",
        ["width"] = width,
        ["verticalContentAlignment"] = "Center",
        ["items"] = new JsonArray([.. items]),
    };

    private static JsonObject Line(string text, string size, bool bolder = false, bool subtle = false,
        string? color = null, bool wrap = false, string? spacing = "Small")
    {
        var block = new JsonObject
        {
            ["type"] = "TextBlock",
            ["text"] = Literal(text),
            ["size"] = size,
            ["wrap"] = wrap,
        };
        if (!wrap) block["maxLines"] = 1; // 1 dong, host cat "..."
        if (bolder) block["weight"] = "Bolder";
        if (subtle) block["isSubtle"] = true;
        if (color is not null) block["color"] = color;
        if (spacing is not null) block["spacing"] = spacing;
        return block;
    }

    // Host ap template Adaptive Card len JSON: "${" trong du lieu nguoi dung se bi hieu la binding.
    // Chen ky tu noi khong do rong (U+2060) de vo hieu hoa ma van hien thi y nguyen.
    private static string Literal(string text) => text.Replace("${", "$\u2060{");
}
