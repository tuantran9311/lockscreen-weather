using System.Text.Json.Nodes;

namespace LockscreenWeather.Core.Tests;

// Seam 5: SmallCard -> Adaptive Card JSON that the Widgets host draws on the lock screen.
public class WidgetCardTests
{
    private static SmallCard Card(CardState state, string? freshness, params string[] details) =>
        new("Tokyo", "5°C", "U ám", 3, details, freshness, state, 0, IsDay: true);

    private static JsonArray Body(SmallCard card) =>
        JsonNode.Parse(WidgetCard.ToAdaptiveCardJson(card))!["body"]!.AsArray();

    private static IEnumerable<JsonObject> TextBlocks(JsonNode node) =>
        node switch
        {
            JsonObject o when (string?)o["type"] == "TextBlock" => [o],
            JsonObject o => o.Select(kv => kv.Value).Where(v => v is not null).SelectMany(v => TextBlocks(v!)),
            JsonArray a => a.Where(v => v is not null).SelectMany(v => TextBlocks(v!)),
            _ => [],
        };

    private static JsonObject Text(SmallCard card, string text) =>
        Assert.Single(TextBlocks(Body(card)), t => (string?)t["text"] == text);

    [Fact]
    public void Card_is_an_adaptive_card_1_5_that_does_not_draw_its_own_background()
    {
        var root = JsonNode.Parse(WidgetCard.ToAdaptiveCardJson(Card(CardState.Fresh, "Cập nhật 19:46", "Cao 9° · Thấp 2°")))!.AsObject();

        Assert.Equal("AdaptiveCard", (string?)root["type"]);
        Assert.Equal("1.5", (string?)root["version"]);
        Assert.Null(root["backgroundImage"]);
        Assert.DoesNotContain("style", root.Select(kv => kv.Key));
    }

    // Layout, round 3:
    //   [icon] [large number + small "°C"]  |  right column, right-aligned: condition (bold) / High·Low / Rain
    //   data time line centered at the bottom of the card.
    // several instances share the DisplayName "Weather" in the title bar of the host
    // -> the place name is back in the card body, as the FIRST line of the right column (small, bold), 1 line, cut with "...".

    private static JsonObject Row(SmallCard card) =>
        Assert.Single(Body(card).OfType<JsonObject>(), o => (string?)o["type"] == "ColumnSet");

    private static JsonArray Columns(SmallCard card) => Row(card)["columns"]!.AsArray();

    [Fact]
    public void Place_name_is_the_first_line_of_the_right_column_because_the_host_header_is_shared()
    {
        var card = Card(CardState.Fresh, "Cập nhật 19:46");

        Assert.Single(Body(card)); // still 1 row
        var name = TextBlocks(Columns(card)[^1]!).First();
        Assert.Equal("Tokyo", (string?)name["text"]);
        Assert.Equal("Small", (string?)name["size"]);
        Assert.Equal("Bolder", (string?)name["weight"]);
        Assert.Equal(1, (int?)name["maxLines"]);
        Assert.Equal("Right", (string?)name["horizontalAlignment"]);
    }

    [Fact]
    public void Left_side_has_a_64px_image_icon_then_a_big_number_with_a_small_unit()
    {
        var card = Card(CardState.Fresh, "Cập nhật 19:46");
        var cols = Columns(card);

        var icon = cols[0]!["items"]![0]!;
        Assert.Equal("Image", (string?)icon["type"]);
        Assert.StartsWith("data:image/png;base64,", (string?)icon["url"]);
        Assert.Equal(WeatherIcons.DataUri(WeatherIcons.ImageFor(3, true)), (string?)icon["url"]);
        Assert.Equal("64px", (string?)icon["width"]);
        Assert.Equal("64px", (string?)icon["height"]);
        Assert.Equal("U ám", (string?)icon["altText"]);

        var rich = cols[1]!["items"]![0]!;
        Assert.Equal("RichTextBlock", (string?)rich["type"]);
        var runs = rich["inlines"]!.AsArray();
        Assert.Equal(["5", "°C"], runs.Select(r => (string?)r!["text"]));
        Assert.Equal("ExtraLarge", (string?)runs[0]!["size"]);
        Assert.Equal("Bolder", (string?)runs[0]!["weight"]);
        Assert.Equal("Small", (string?)runs[1]!["size"]);
    }

    [Fact]
    public void Right_column_fills_the_free_space_with_condition_and_details_right_aligned()
    {
        var card = Card(CardState.Fresh, "Cập nhật 22:46", "Cao 11° · Thấp 1°", "Mưa 2%");
        var right = Columns(card)[^1]!;

        Assert.Equal("stretch", (string?)right["width"]);
        var lines = TextBlocks(right).ToList();
        Assert.Equal(["Tokyo", "U ám", "Cao 11° · Thấp 1°", "Mưa 2%", "Cập nhật 22:46"], lines.Select(l => (string?)l["text"]));
        Assert.All(lines, l =>
        {
            Assert.Equal("Right", (string?)l["horizontalAlignment"]);
            Assert.Equal(1, (int?)l["maxLines"]);
        });
        // Condition: white bold text in normal size like the Windows sample; details: small, dimmed.
        Assert.Equal("Default", (string?)lines[1]["size"]);
        Assert.Equal("Bolder", (string?)lines[1]["weight"]);
        Assert.Null(lines[1]["isSubtle"]);
        Assert.All(lines.Skip(2), l =>
        {
            Assert.Equal("Small", (string?)l["size"]);
            Assert.True((bool?)l["isSubtle"]);
        });
    }

    [Fact]
    public void Update_line_is_the_last_line_of_the_right_column_so_the_body_is_one_row()
    {
        // Round 5: the separate "Updated" line at the bottom of the card was removed -> the height goes to icon + temperature.
        var card = Card(CardState.Fresh, "Cập nhật 22:46", "Cao 11° · Thấp 1°", "Mưa 2%");

        Assert.Single(Body(card));
        var last = TextBlocks(Columns(card)[^1]!).Last();
        Assert.Equal("Cập nhật 22:46", (string?)last["text"]);
        Assert.Equal("Small", (string?)last["size"]);
        Assert.Equal("Right", (string?)last["horizontalAlignment"]);
    }

    [Fact]
    public void Update_line_alone_still_gets_a_right_column()
    {
        var card = Card(CardState.Fresh, "Cập nhật 22:46") with { Condition = null };

        Assert.Equal(["Tokyo", "Cập nhật 22:46"], TextBlocks(Columns(card)[^1]!).Select(t => (string?)t["text"]));
    }

    [Fact]
    public void Temperature_that_does_not_parse_as_number_and_unit_is_shown_whole()
    {
        var card = Card(CardState.Fresh, "Cập nhật 22:46") with { Temperature = "—" };

        var runs = Columns(card)[1]!["items"]![0]!["inlines"]!.AsArray();
        Assert.Equal(["—"], runs.Select(r => (string?)r!["text"]));
    }

    [Fact]
    public void Condition_text_is_left_out_when_turned_off_but_the_icon_stays()
    {
        var card = Card(CardState.Fresh, "Cập nhật 19:46") with { Condition = null };

        Assert.DoesNotContain(TextBlocks(Body(card)), t => (string?)t["text"] == "U ám");
        Assert.Equal("Image", (string?)Columns(card)[0]!["items"]![0]!["type"]); // the icon is still there
    }

    [Theory]
    [InlineData(CardState.Stale, "Cũ · 19:46", "Warning")]
    [InlineData(CardState.Offline, "Mất mạng · dữ liệu 19:46", "Attention")]
    [InlineData(CardState.DataError, "Lỗi dữ liệu · dữ liệu 19:46", "Attention")]
    public void Stale_and_error_lines_use_warning_and_attention_colors_and_are_not_subtle(CardState state, string text, string color)
    {
        var line = Text(Card(state, text), text);

        Assert.Equal(color, (string?)line["color"]);
        Assert.Null(line["isSubtle"]);
    }

    [Fact]
    public void Fresh_update_line_has_no_alert_color()
    {
        Assert.Null(Text(Card(CardState.Fresh, "Cập nhật 19:46"), "Cập nhật 19:46")["color"]);
    }

    [Fact]
    public void No_data_card_is_never_empty()
    {
        var card = new SmallCard("Tokyo", null, null, null, [], "Chưa có dữ liệu — mở app để thiết lập", CardState.NoData, 0, null);

        var texts = TextBlocks(Body(card)).Select(t => (string?)t["text"]).ToList();

        Assert.Equal(["Tokyo", "Chưa có dữ liệu — mở app để thiết lập"], texts);
    }

    [Fact]
    public void Card_for_a_slot_without_place_has_only_the_guidance_line()
    {
        var texts = TextBlocks(Body(CardFormatter.NoPlaceForSlot(UiLanguage.Vietnamese))).Select(t => (string?)t["text"]).ToList();

        Assert.Equal(["Chưa có địa điểm cho ô này — thêm trong app"], texts);
    }

    [Fact]
    public void Card_text_is_escaped_as_json_and_not_read_as_template_binding()
    {
        var card = Card(CardState.Fresh, "Cập nhật 19:46") with { Condition = "A \"B\" ${x}" };

        // The host may apply the Adaptive Card template: "${" must be disabled.
        string json = WidgetCard.ToAdaptiveCardJson(card);
        Assert.DoesNotContain("${", json, StringComparison.Ordinal); // culture-aware comparison ignores U+2060
        Assert.Contains(TextBlocks(Body(card)), t => ((string?)t["text"])!.StartsWith("A \"B\""));
    }

    [Theory]
    [InlineData(0, true, "sun")]
    [InlineData(0, false, "crescent_moon")]
    [InlineData(0, null, "sun")]
    [InlineData(1, true, "sun_behind_small_cloud")]
    [InlineData(2, false, "cloud")]
    [InlineData(3, true, "cloud")]
    [InlineData(45, true, "fog")]
    [InlineData(53, true, "cloud_with_rain")]
    [InlineData(61, true, "cloud_with_rain")]
    [InlineData(80, true, "sun_behind_rain_cloud")]
    [InlineData(80, false, "cloud_with_rain")]
    [InlineData(73, true, "cloud_with_snow")]
    [InlineData(95, false, "cloud_with_lightning_and_rain")]
    [InlineData(42, true, "thermometer")]
    public void Weather_icon_follows_wmo_code_and_day_or_night(int code, bool? isDay, string expected)
    {
        Assert.Equal(expected, WeatherIcons.ImageFor(code, isDay));
    }

    [Fact]
    public void Every_icon_is_an_embedded_png()
    {
        foreach (var name in WeatherIcons.AllImages)
        {
            byte[] png = Convert.FromBase64String(WeatherIcons.DataUri(name)["data:image/png;base64,".Length..]);
            Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], png[..4]);
        }
        Assert.Equal(11, WeatherIcons.AllImages.Count);
    }
}
