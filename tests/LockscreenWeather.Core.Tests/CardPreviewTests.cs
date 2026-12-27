namespace LockscreenWeather.Core.Tests;

// card preview = XAML simulation read from THE VERY JSON
// of the formatter. The pure part (without WinUI) is in Core: JSON -> mapped display model
// (Small/Default/ExtraLarge -> 12/14/28 px; Bolder -> SemiBold; color -> color key; isSubtle -> opacity 0.8).
public class CardPreviewParseTests
{
    private static string Golden(string name) => Fixtures.Read(GoldenCards.FileName(name));

    private static SmallCard GoldenCard(string name) => GoldenCards.All.Single(g => g.Name == name).Card;

    private static PreviewRow MainRow(PreviewCard card) => Assert.IsType<PreviewRow>(Assert.Single(card.Body));

    private static IReadOnlyList<PreviewText> RightLines(PreviewCard card) =>
        MainRow(card).Columns.Single(c => c.Stretch).Items.Cast<PreviewText>().ToList();

    private static IReadOnlyList<PreviewRun> TemperatureRuns(PreviewCard card) =>
        MainRow(card).Columns.Where(c => !c.Stretch).SelectMany(c => c.Items).OfType<PreviewText>().Single().Runs;

    [Fact]
    public void Fresh_golden_card_maps_to_icon_temperature_and_right_column()
    {
        var card = CardPreview.Parse(Golden("fresh-c-condition-2details"));
        var row = MainRow(card);

        Assert.Equal(3, row.Columns.Count);
        Assert.False(row.Columns[0].Stretch);
        var image = Assert.IsType<PreviewImage>(Assert.Single(row.Columns[0].Items));
        Assert.Equal(64, image.Width);
        Assert.Equal(64, image.Height);
        Assert.Equal(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }, image.Png.Take(4).ToArray());

        var temp = TemperatureRuns(card);
        Assert.Equal(["5", "°C"], temp.Select(r => r.Text));
        Assert.Equal(CardPreview.ExtraLargePx, temp[0].FontSize);
        Assert.True(temp[0].SemiBold);
        Assert.Equal(CardPreview.SmallPx, temp[1].FontSize);
        Assert.False(temp[1].SemiBold);
        Assert.All(temp, r => Assert.Equal(PreviewColor.Default, r.Color));

        var right = RightLines(card);
        Assert.Equal(["Tokyo", "Gần như quang", "Cao 11° · Thấp 1°", "Mưa 2%", "Cập nhật 22:46"], right.Select(l => l.Runs.Single().Text));
        Assert.All(right, l => Assert.True(l.AlignRight));
        Assert.All(right, l => Assert.Equal(1, l.MaxLines));

        var name = right[0].Runs.Single();
        Assert.Equal((CardPreview.SmallPx, true, false), (name.FontSize, name.SemiBold, name.Subtle));
        var condition = right[1].Runs.Single();
        Assert.Equal((CardPreview.DefaultPx, true, false), (condition.FontSize, condition.SemiBold, condition.Subtle));
        foreach (var detail in right.Skip(2))
            Assert.Equal((CardPreview.SmallPx, false, true), (detail.Runs.Single().FontSize, detail.Runs.Single().SemiBold, detail.Runs.Single().Subtle));
    }

    [Fact]
    public void Spacing_maps_none_small_and_default()
    {
        var right = RightLines(CardPreview.Parse(Golden("fresh-c-condition-2details")));
        Assert.Equal(CardPreview.DefaultSpacingPx, right[0].SpacingTop); // name: spacing not set -> default
        Assert.All(right.Skip(1), l => Assert.Equal(0, l.SpacingTop)); // "None"
    }

    [Theory]
    [MemberData(nameof(AppearanceCardTests.GoldenNames), MemberType = typeof(AppearanceCardTests))]
    public void Every_golden_card_parses_without_unsupported_elements(string name)
    {
        var card = CardPreview.Parse(Golden(name));
        Assert.NotEmpty(card.Body);
        Assert.Empty(Flatten(card.Body).OfType<PreviewUnsupported>());
    }

    [Fact]
    public void No_data_card_is_plain_wrapped_lines()
    {
        var card = CardPreview.Parse(Golden("no-data-named"));
        var lines = card.Body.Cast<PreviewText>().ToList();
        Assert.Equal(2, lines.Count);
        Assert.Equal("Tokyo", lines[0].Runs.Single().Text);
        Assert.True(lines[1].Wrap);
        Assert.Null(lines[1].MaxLines);
        Assert.True(lines[1].Runs.Single().Subtle);
    }

    [Fact]
    public void Accent_small_knob_reaches_temperature_and_condition_only()
    {
        var json = WidgetCard.ToAdaptiveCardJson(GoldenCard("fresh-c-condition-2details"), new CardAppearance(CardColor.Accent, CardTextSize.Small));
        var card = CardPreview.Parse(json);

        var temp = TemperatureRuns(card);
        Assert.Equal(CardPreview.SmallPx, temp[0].FontSize);
        Assert.All(temp, r => Assert.Equal(PreviewColor.Accent, r.Color));

        var right = RightLines(card);
        Assert.Equal((CardPreview.SmallPx, PreviewColor.Accent), (right[1].Runs[0].FontSize, right[1].Runs[0].Color));
        Assert.Equal(PreviewColor.Default, right[0].Runs[0].Color); // name
        Assert.All(right.Skip(2), l => Assert.Equal(PreviewColor.Default, l.Runs[0].Color)); // details + time
    }

    [Fact]
    public void Bold_off_removes_semibold_from_temperature_and_condition()
    {
        var json = WidgetCard.ToAdaptiveCardJson(GoldenCard("fresh-c-condition-2details"), new CardAppearance(Bold: false));
        var card = CardPreview.Parse(json);
        Assert.False(TemperatureRuns(card)[0].SemiBold);
        Assert.False(RightLines(card)[1].Runs[0].SemiBold);
        Assert.True(RightLines(card)[0].Runs[0].SemiBold); // the place name stays bold
    }

    public static TheoryData<string, PreviewColor, CardColor, CardTextSize, bool> AlertStatesUnderAllKnobs()
    {
        var data = new TheoryData<string, PreviewColor, CardColor, CardTextSize, bool>();
        foreach (var (state, expected) in new[] { ("stale", PreviewColor.Warning), ("offline", PreviewColor.Attention), ("data-error", PreviewColor.Attention) })
            foreach (var color in Enum.GetValues<CardColor>())
                foreach (var size in Enum.GetValues<CardTextSize>())
                    foreach (bool bold in new[] { true, false })
                        data.Add(state, expected, color, size, bold);
        return data;
    }

    [Theory]
    [MemberData(nameof(AlertStatesUnderAllKnobs))]
    public void Freshness_alert_color_survives_every_knob_in_the_preview(string state, PreviewColor expected, CardColor color, CardTextSize size, bool bold)
    {
        var json = WidgetCard.ToAdaptiveCardJson(GoldenCard(state), new CardAppearance(color, size, bold));
        var freshness = RightLines(CardPreview.Parse(json))[^1].Runs.Single();
        Assert.Equal(expected, freshness.Color);
        Assert.False(freshness.Subtle);
    }

    [Fact]
    public void Unknown_element_becomes_unsupported_node_instead_of_throwing()
    {
        var card = CardPreview.Parse("""{"type":"AdaptiveCard","version":"1.5","body":[{"type":"FactSet","facts":[]},{"type":"TextBlock","text":"ok"}]}""");
        Assert.Equal("FactSet", Assert.IsType<PreviewUnsupported>(card.Body[0]).Type);
        Assert.Equal("ok", Assert.IsType<PreviewText>(card.Body[1]).Runs.Single().Text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{not json")]
    [InlineData("""{"type":"AdaptiveCard"}""")]
    [InlineData("[]")]
    public void Invalid_card_json_throws_format_exception(string json) =>
        Assert.Throws<FormatException>(() => CardPreview.Parse(json));

    [Fact]
    public void Palette_has_distinct_colors_and_white_default()
    {
        var all = Enum.GetValues<PreviewColor>().Select(CardPreview.Argb).ToList();
        Assert.Equal(all.Count, all.Distinct().Count());
        Assert.Equal(0xFFFFFFFFu, CardPreview.Argb(PreviewColor.Default));
        Assert.Equal(0.8, CardPreview.SubtleOpacity);
    }

    private static IEnumerable<PreviewElement> Flatten(IEnumerable<PreviewElement> items) =>
        items.SelectMany(e => e is PreviewRow row ? row.Columns.SelectMany(c => Flatten(c.Items)).Prepend(e) : [e]);
}

// JSON source of the preview = EXACTLY the provider's path; no cache yet -> sample data built into Core.
public class CardPreviewSourceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 21, 0, 0, TimeSpan.FromHours(9));

    private static PlaceConfig Place(CardAppearance? look = null, IReadOnlyList<Metric>? metrics = null) =>
        new("tokyo", "Tokyo", 35.6895, 139.6917, "Asia/Tokyo", metrics ?? AppConfig.DefaultMetrics, Appearance: look);

    private static AppConfig Config(PlaceConfig place) => new(AppConfig.CurrentSchemaVersion, [place], TimeSpan.FromMinutes(30));

    private static PlaceWeatherResult NoData => new("tokyo", Freshness.NoData, null, null, null);

    [Fact]
    public void Without_cache_uses_sample_data_and_says_so()
    {
        var place = Place();
        var source = CardPreview.SourceFor(Config(place), place, NoData, Screens.Vietnamese, Now);

        Assert.True(source.IsSample);
        Assert.Null(source.DataTime);
        var card = CardPreview.Parse(source.Json);
        Assert.IsType<PreviewRow>(Assert.Single(card.Body)); // a real card, not the "no data yet" card
        Assert.Contains("Tokyo", source.Json);
    }

    [Fact]
    public void Sample_data_fills_every_detail_metric_so_the_preview_never_shows_gaps()
    {
        var sample = CardPreview.SampleResult("x", Now, "Asia/Tokyo");
        foreach (var metric in new[] { Metric.FeelsLike, Metric.HighLow, Metric.Humidity, Metric.Wind, Metric.Pressure, Metric.UvIndex, Metric.PrecipitationChance, Metric.SunriseSunset })
        {
            var settings = new CardSettings("X", TemperatureUnit.Celsius, UiLanguage.Vietnamese, [Metric.Temperature, Metric.Condition, metric, Metric.UpdatedAt]);
            var card = CardFormatter.Format(sample, settings, Now, TimeSpan.FromMinutes(30));
            Assert.Single(card.Details);
            Assert.Equal(CardState.Fresh, card.State);
        }
    }

    [Fact]
    public void With_cache_formats_exactly_like_the_provider_path()
    {
        var place = Place(new CardAppearance(CardColor.Good, CardTextSize.Small));
        var config = Config(place);
        var stored = CardPreview.SampleResult("tokyo", Now.AddMinutes(-20), "Asia/Tokyo") with { Freshness = Freshness.Stored };

        var source = CardPreview.SourceFor(config, place, stored, Screens.Vietnamese, Now);

        string expected = WidgetCard.ToAdaptiveCardJson(
            CardFormatter.Format(stored, config.CardSettingsFor(place, Screens.Vietnamese), Now, config.RefreshInterval), place.Appearance);
        Assert.False(source.IsSample);
        Assert.Equal(expected, source.Json);
        Assert.Equal(Now.AddMinutes(-20), source.DataTime);
    }

    [Fact]
    public void Old_cache_shows_stale_line_with_warning_color()
    {
        var place = Place(new CardAppearance(CardColor.Accent));
        var stored = CardPreview.SampleResult("tokyo", Now.AddHours(-3), "Asia/Tokyo") with { Freshness = Freshness.Stored };

        var source = CardPreview.SourceFor(Config(place), place, stored, Screens.Vietnamese, Now);

        var right = CardPreview.Parse(source.Json).Body.OfType<PreviewRow>().Single().Columns.Single(c => c.Stretch).Items.Cast<PreviewText>().ToList();
        Assert.StartsWith("Cũ · ", right[^1].Runs.Single().Text);
        Assert.Equal(PreviewColor.Warning, right[^1].Runs.Single().Color);
    }
}

// Compact status line of the EDIT WIDGETS screen.
public class EditStatusTests
{
    [Fact]
    public void Summary_lists_places_pins_widget_estimate_and_app_calls()
    {
        Assert.Equal("2/4 địa điểm · 2 widget đang ghim · Widget ~192 lượt/ngày (ước tính) · App hôm nay 7 lượt",
            EditStatus.Summary(UiLanguage.Vietnamese, places: 2, pinned: 2, widgetCallsPerDay: 192, appCallsToday: 7));
    }

    [Fact]
    public void Summary_keeps_fractional_app_calls_and_unknown_pins()
    {
        Assert.Equal("0/4 địa điểm · không đọc được số widget ghim · Widget ~0 lượt/ngày (ước tính) · App hôm nay 4,6 lượt",
            EditStatus.Summary(UiLanguage.Vietnamese, places: 0, pinned: null, widgetCallsPerDay: 0, appCallsToday: 4.6));
    }

}

// The color swatch of step 3 uses the SAME color key as the preview: 1 single mapping CardColor -> PreviewColor in Core,
// matching the JSON path (knob -> "color" -> Parse).
public class PreviewColorMapTests
{
    [Theory]
    [InlineData(CardColor.Default, PreviewColor.Default)]
    [InlineData(CardColor.Accent, PreviewColor.Accent)]
    [InlineData(CardColor.Good, PreviewColor.Good)]
    [InlineData(CardColor.Warning, PreviewColor.Warning)]
    [InlineData(CardColor.Attention, PreviewColor.Attention)]
    public void Knob_color_maps_to_the_same_preview_color_as_the_rendered_card(CardColor knob, PreviewColor expected)
    {
        Assert.Equal(expected, CardPreview.ColorFor(knob));
        var card = new SmallCard("X", "5°C", "Quang", 0, [], "Cập nhật 12:00", CardState.Fresh, 0, true);
        var temp = CardPreview.Parse(WidgetCard.ToAdaptiveCardJson(card, new CardAppearance(knob)))
            .Body.OfType<PreviewRow>().Single().Columns.Where(c => !c.Stretch).SelectMany(c => c.Items).OfType<PreviewText>().Single();
        Assert.Equal(expected, temp.Runs[0].Color);
    }
}
