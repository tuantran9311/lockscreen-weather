using System.Text.Json.Nodes;

namespace LockscreenWeather.Core.Tests;

// nui ngoai hinh tren the. Mac dinh = JSON hien tai (golden, sinh tu HEAD 2f8a6e8).
// Mau ap cho run nhiet do + dong trang thai; co Nho = size Small; dam tat = bo weight Bolder.
// Dong moc du lieu (Cu/Mat mang/Loi du lieu) KHONG bi nui ghi de.
public class AppearanceCardTests
{
    public static TheoryData<string> GoldenNames()
    {
        var data = new TheoryData<string>();
        foreach (var (name, _) in GoldenCards.All) data.Add(name);
        return data;
    }

    private static SmallCard Golden(string name) => GoldenCards.All.Single(g => g.Name == name).Card;

    private static string GoldenJson(string name) => Fixtures.Read(GoldenCards.FileName(name));

    [Theory]
    [MemberData(nameof(GoldenNames))]
    public void Default_appearance_produces_the_exact_json_of_the_card_before_appearance_existed(string name)
    {
        var card = Golden(name);
        string expected = GoldenJson(name);

        Assert.Equal(expected, WidgetCard.ToAdaptiveCardJson(card));
        Assert.Equal(expected, WidgetCard.ToAdaptiveCardJson(card, null));
        Assert.Equal(expected, WidgetCard.ToAdaptiveCardJson(card, CardAppearance.Default));
        Assert.Equal(expected, WidgetCard.ToAdaptiveCardJson(card, new CardAppearance()));
    }

    public static TheoryData<CardColor, CardTextSize, bool> AllKnobs()
    {
        var data = new TheoryData<CardColor, CardTextSize, bool>();
        foreach (var color in Enum.GetValues<CardColor>())
            foreach (var size in Enum.GetValues<CardTextSize>())
                foreach (bool bold in new[] { true, false })
                    data.Add(color, size, bold);
        return data;
    }

    [Theory]
    [MemberData(nameof(AllKnobs))]
    public void Data_time_line_keeps_its_alert_color_and_style_under_every_knob(CardColor color, CardTextSize size, bool bold)
    {
        var appearance = new CardAppearance(color, size, bold);
        foreach (var (name, expectedColor) in new[] { ("stale", "Warning"), ("offline", "Attention"), ("data-error", "Attention"), ("fresh-c-condition-2details", (string?)null) })
        {
            var card = Golden(name);
            var line = Text(Json(card, appearance), card.FreshnessText!);
            var before = Text(Json(card, null), card.FreshnessText!);

            Assert.Equal(expectedColor, (string?)line["color"]);
            Assert.True(JsonNode.DeepEquals(before, line), $"{name}: dong moc du lieu bi doi boi {appearance}");
        }
    }

    [Theory]
    [MemberData(nameof(AllKnobs))]
    public void Knobs_never_change_text_icon_or_order(CardColor color, CardTextSize size, bool bold)
    {
        foreach (var (name, card) in GoldenCards.All)
        {
            var styled = Json(card, new CardAppearance(color, size, bold));
            var plain = Json(card, null);

            Assert.Equal(Texts(plain), Texts(styled));
            Assert.Equal(Images(plain), Images(styled));
        }
    }

    [Theory]
    [InlineData(CardColor.Accent, "Accent")]
    [InlineData(CardColor.Good, "Good")]
    [InlineData(CardColor.Warning, "Warning")]
    [InlineData(CardColor.Attention, "Attention")]
    public void Color_goes_on_the_temperature_runs_and_the_condition_line_only(CardColor color, string expected)
    {
        var card = Golden("fresh-c-condition-2details");
        var root = Json(card, new CardAppearance(Color: color));

        var runs = Runs(root);
        Assert.Equal(2, runs.Count); // "5" + "°C"
        Assert.All(runs, r => Assert.Equal(expected, (string?)r["color"]));
        Assert.Equal(expected, (string?)Text(root, "Gần như quang")["color"]);
        // Chi 3 cho co mau: 2 run + dong trang thai. Ten, muc phu, moc du lieu (Fresh) khong mau.
        Assert.Equal(3, Colored(root).Count);
    }

    [Fact]
    public void Color_without_condition_text_goes_on_the_temperature_only()
    {
        var root = Json(Golden("fresh-no-condition"), new CardAppearance(Color: CardColor.Good));

        Assert.All(Runs(root), r => Assert.Equal("Good", (string?)r["color"]));
        Assert.Equal(Runs(root).Count, Colored(root).Count);
    }

    [Fact]
    public void Default_color_writes_no_color_property()
    {
        var root = Json(Golden("fresh-c-condition-2details"), new CardAppearance(CardColor.Default, CardTextSize.Small, Bold: false));

        Assert.Empty(Colored(root));
    }

    [Fact]
    public void Small_size_shrinks_the_temperature_number_and_condition()
    {
        var card = Golden("fresh-c-condition-2details");
        var root = Json(card, new CardAppearance(Size: CardTextSize.Small));
        var plain = Json(card, null);

        var runs = Runs(root);
        Assert.Equal("Small", (string?)runs[0]["size"]); // so: ExtraLarge -> Small
        Assert.Equal("Small", (string?)runs[1]["size"]); // "°C" von da Small
        Assert.Equal("Small", (string?)Text(root, "Gần như quang")["size"]);
        // Moi dong cot phai deu Small; cac dong von Small khong doi gi.
        Assert.All(TextBlocks(root), t => Assert.Equal("Small", (string?)t["size"]));
        foreach (var t in new[] { "Tokyo", "Cao 11° · Thấp 1°", "Mưa 2%", "Cập nhật 22:46" })
            Assert.True(JsonNode.DeepEquals(Text(plain, t), Text(root, t)), t);
    }

    [Fact]
    public void Bold_off_removes_weight_from_temperature_and_condition_but_not_from_the_name()
    {
        var root = Json(Golden("fresh-c-condition-2details"), new CardAppearance(Bold: false));

        Assert.All(Runs(root), r => Assert.Null(r["weight"]));
        Assert.Null(Text(root, "Gần như quang")["weight"]);
        Assert.Equal("Bolder", (string?)Text(root, "Tokyo")["weight"]);
    }

    [Fact]
    public void Unparsed_temperature_run_still_takes_the_knobs()
    {
        var run = Assert.Single(Runs(Json(Golden("temperature-unparsed"), new CardAppearance(CardColor.Accent, CardTextSize.Small, false))));

        Assert.Equal("Accent", (string?)run["color"]);
        Assert.Equal("Small", (string?)run["size"]);
        Assert.Null(run["weight"]);
    }

    [Theory]
    [InlineData("no-data-named")]
    [InlineData("no-place-slot")]
    [InlineData("no-place-slot-en")]
    public void Guidance_cards_ignore_the_knobs(string name)
    {
        string json = WidgetCard.ToAdaptiveCardJson(Golden(name), new CardAppearance(CardColor.Attention, CardTextSize.Small, false));

        Assert.Equal(GoldenJson(name), json);
    }

    // ---- tien ich ----

    private static JsonObject Json(SmallCard card, CardAppearance? appearance) =>
        JsonNode.Parse(WidgetCard.ToAdaptiveCardJson(card, appearance))!.AsObject();

    private static IEnumerable<JsonObject> Walk(JsonNode? node) => node switch
    {
        JsonObject o => new[] { o }.Concat(o.SelectMany(kv => Walk(kv.Value))),
        JsonArray a => a.SelectMany(Walk),
        _ => [],
    };

    private static List<JsonObject> Runs(JsonObject root) => Walk(root).Where(o => (string?)o["type"] == "TextRun").ToList();

    private static List<JsonObject> TextBlocks(JsonObject root) => Walk(root).Where(o => (string?)o["type"] == "TextBlock").ToList();

    private static List<JsonObject> Colored(JsonObject root) => Walk(root).Where(o => o["color"] is not null).ToList();

    private static JsonObject Text(JsonObject root, string text) => Assert.Single(TextBlocks(root), t => (string?)t["text"] == text);

    private static List<string?> Texts(JsonObject root) =>
        Walk(root).Where(o => (string?)o["type"] is "TextRun" or "TextBlock").Select(o => (string?)o["text"]).ToList();

    private static List<string> Images(JsonObject root) =>
        Walk(root).Where(o => (string?)o["type"] == "Image").Select(o => (string?)o["url"] + "|" + (string?)o["altText"]).ToList();
}
