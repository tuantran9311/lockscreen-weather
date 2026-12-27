using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LockscreenWeather.Core;

/// <summary>Color key of the preview (mapped from the Adaptive Card "color"; Light/Dark/unknown -> Default).</summary>
public enum PreviewColor { Default, Accent, Good, Warning, Attention }

/// <summary>1 mapped piece of text: font size (px), bold, color, isSubtle.</summary>
public sealed record PreviewRun(string Text, double FontSize, bool SemiBold, PreviewColor Color, bool Subtle);

public abstract record PreviewElement;

/// <summary>TextBlock (1 run) or RichTextBlock (several runs). MaxLines null = unlimited.</summary>
public sealed record PreviewText(IReadOnlyList<PreviewRun> Runs, bool AlignRight, int? MaxLines, bool Wrap, double SpacingTop) : PreviewElement;

public sealed record PreviewImage(byte[] Png, double Width, double Height, string? AltText) : PreviewElement;

public sealed record PreviewColumn(bool Stretch, IReadOnlyList<PreviewElement> Items);

public sealed record PreviewRow(IReadOnlyList<PreviewColumn> Columns) : PreviewElement;

/// <summary>Element the preview does not support yet: shows the type name, does not throw.</summary>
public sealed record PreviewUnsupported(string Type) : PreviewElement;

public sealed record PreviewCard(IReadOnlyList<PreviewElement> Body);

/// <summary>Card JSON fed to the preview + where the data comes from (widget cache or sample data).</summary>
public sealed record PreviewSource(string Json, bool IsSample, DateTimeOffset? DataTime);

/// <summary>
/// Card preview: reads THE VERY card JSON that the provider pushes to the host
/// and maps it to a plain display model (the app draws it with XAML). APPROXIMATE only: the Widgets host uses its own HostConfig,
/// which is not public -> the app always says "Simulation — the lock screen shows the real result".
/// </summary>
public static class CardPreview
{
    public const double SmallPx = 12, DefaultPx = 14, MediumPx = 17, LargePx = 21, ExtraLargePx = 28;
    public const double DefaultSpacingPx = 8;
    public const double SubtleOpacity = 0.8;

    /// <summary>Approximate colors on a dark background (ARGB). Default = white.</summary>
    public static uint Argb(PreviewColor color) => color switch
    {
        PreviewColor.Accent => 0xFF60CDFF,
        PreviewColor.Good => 0xFF6CCB5F,
        PreviewColor.Warning => 0xFFFCE100,
        PreviewColor.Attention => 0xFFFF99A4,
        _ => 0xFFFFFFFF,
    };

    /// <summary>Preview color key of 1 color knob (color swatch of step 3) - same result as the path JSON -> Parse.</summary>
    public static PreviewColor ColorFor(CardColor color) => Color(new CardAppearance(color).AdaptiveColor);

    /// <summary>Reads card JSON. Broken JSON / not an AdaptiveCard with a body -> FormatException.</summary>
    public static PreviewCard Parse(string json)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"Card JSON could not be read: {ex.Message}", ex);
        }
        if (root is not JsonObject obj || Str(obj, "type") != "AdaptiveCard" || obj["body"] is not JsonArray body)
            throw new FormatException("Not an Adaptive Card with a body.");
        return new PreviewCard(Elements(body));
    }

    private static List<PreviewElement> Elements(JsonArray? items) =>
        items is null ? [] : [.. items.OfType<JsonObject>().Select(Element)];

    private static PreviewElement Element(JsonObject e)
    {
        string type = Str(e, "type") ?? "?";
        switch (type)
        {
            case "ColumnSet":
                return new PreviewRow([.. (e["columns"] as JsonArray ?? []).OfType<JsonObject>().Select(c =>
                    new PreviewColumn(string.Equals(Str(c, "width"), "stretch", StringComparison.OrdinalIgnoreCase), Elements(c["items"] as JsonArray)))]);
            case "Image":
                return Image(e) ?? (PreviewElement)new PreviewUnsupported("Image");
            case "TextBlock":
                return Text(e, [Run(e)]);
            case "RichTextBlock":
                return Text(e, [.. (e["inlines"] as JsonArray ?? []).OfType<JsonObject>().Where(r => Str(r, "type") == "TextRun").Select(Run)]);
            default:
                return new PreviewUnsupported(type);
        }
    }

    private static PreviewImage? Image(JsonObject e)
    {
        const string prefix = "data:image/png;base64,";
        string? url = Str(e, "url");
        if (url is null || !url.StartsWith(prefix, StringComparison.Ordinal)) return null;
        byte[] png;
        try { png = Convert.FromBase64String(url[prefix.Length..]); }
        catch (FormatException) { return null; }
        return new PreviewImage(png, Pixels(Str(e, "width")), Pixels(Str(e, "height")), Str(e, "altText"));
    }

    private static double Pixels(string? value) =>
        value is not null && value.EndsWith("px", StringComparison.Ordinal) &&
        double.TryParse(value[..^2], NumberStyles.Float, CultureInfo.InvariantCulture, out double px) ? px : double.NaN;

    private static PreviewText Text(JsonObject block, IReadOnlyList<PreviewRun> runs)
    {
        bool wrap = block["wrap"] is JsonValue w && w.TryGetValue(out bool b) && b;
        int? maxLines = block["maxLines"] is JsonValue m && m.TryGetValue(out int n) && n > 0 ? n : null;
        return new PreviewText(runs, string.Equals(Str(block, "horizontalAlignment"), "Right", StringComparison.OrdinalIgnoreCase),
            maxLines, wrap, Spacing(Str(block, "spacing")));
    }

    private static PreviewRun Run(JsonObject r) => new(
        Str(r, "text") ?? "",
        Size(Str(r, "size")),
        string.Equals(Str(r, "weight"), "Bolder", StringComparison.OrdinalIgnoreCase),
        Color(Str(r, "color")),
        r["isSubtle"] is JsonValue s && s.TryGetValue(out bool subtle) && subtle);

    private static double Size(string? size) => size?.ToLowerInvariant() switch
    {
        "small" => SmallPx,
        "medium" => MediumPx,
        "large" => LargePx,
        "extralarge" => ExtraLargePx,
        _ => DefaultPx,
    };

    // Default Adaptive Card spacing (approximate; the HostConfig of the host is not public).
    private const double SmallSpacingPx = 4, MediumSpacingPx = 12, LargeSpacingPx = 16, ExtraLargeSpacingPx = 24;

    private static double Spacing(string? spacing) => spacing?.ToLowerInvariant() switch
    {
        "none" => 0,
        "small" => SmallSpacingPx,
        "medium" => MediumSpacingPx,
        "large" => LargeSpacingPx,
        "extralarge" => ExtraLargeSpacingPx,
        _ => DefaultSpacingPx,
    };

    private static PreviewColor Color(string? color) => color?.ToLowerInvariant() switch
    {
        "accent" => PreviewColor.Accent,
        "good" => PreviewColor.Good,
        "warning" => PreviewColor.Warning,
        "attention" => PreviewColor.Attention,
        _ => PreviewColor.Default,
    };

    private static string? Str(JsonObject o, string key) =>
        o[key] is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    // ---- Source of the JSON ----

    /// <summary>
    /// Preview JSON for 1 place, through EXACTLY the provider's path:
    /// WidgetCard(CardFormatter.Format(cached result, CardSettingsFor(place), now, interval), place.Appearance).
    /// No cache yet (NoData) -> sample data (IsSample), so that the look of the card is still visible.
    /// </summary>
    public static PreviewSource SourceFor(AppConfig config, PlaceConfig place, PlaceWeatherResult stored, DisplaySettings system, DateTimeOffset now)
    {
        bool sample = stored.Weather is null || stored.FetchedAt is null;
        var result = sample ? SampleResult(place.Id, now, place.TimeZone) : stored;
        var settings = config.CardSettingsFor(place, system);
        var card = CardFormatter.Format(result, settings, now, config.RefreshInterval);
        return new PreviewSource(WidgetCard.ToAdaptiveCardJson(card, place.Appearance, settings.Language), sample, sample ? null : stored.FetchedAt);
    }

    /// <summary>Sample data (no network): has all details, fetched at fetchedAt, in the time zone of the place.</summary>
    public static PlaceWeatherResult SampleResult(string placeId, DateTimeOffset fetchedAt, string? timeZoneId)
    {
        TimeSpan offset = TimeSpan.Zero;
        string zoneId = timeZoneId ?? "UTC";
        try { offset = TimeZoneInfo.FindSystemTimeZoneById(zoneId).GetUtcOffset(fetchedAt); }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException) { zoneId = "UTC"; }

        var local = fetchedAt.ToOffset(offset);
        var today = DateOnly.FromDateTime(local.DateTime);
        var days = Enumerable.Range(-1, 3).Select(i =>
        {
            var date = today.AddDays(i);
            var midnight = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), offset);
            return new DailyForecast(date, 21, 14, 40, midnight.AddHours(6).AddMinutes(50), midnight.AddHours(16).AddMinutes(50), 2, 4);
        }).ToList();
        var current = new CurrentConditions(local, 18.4, 17.1, 2, 64, 11.5, 140, 1016.2, 3.2, true);
        var weather = new WeatherSnapshot(zoneId, (int)offset.TotalSeconds, current, days, []);
        return new PlaceWeatherResult(placeId, Freshness.Fresh, weather, fetchedAt, null);
    }
}
