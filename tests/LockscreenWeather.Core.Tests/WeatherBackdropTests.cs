namespace LockscreenWeather.Core.Tests;

// backdrop group from the WMO code + the day/night flag already available (0 new requests); no data / unknown code -> default backdrop (null).
public class WeatherBackdropTests
{
    private static readonly DateTimeOffset Noon = DateTimeOffset.Parse("2026-12-24T12:00:00+09:00");

    private static PlaceWeatherResult Result(int code, bool? isDay, DateTimeOffset? observed = null, DailyForecast[]? days = null) =>
        new("p", Freshness.Fresh,
            new WeatherSnapshot("Asia/Tokyo", 9 * 3600,
                new CurrentConditions(observed ?? Noon, 5, null, code, null, null, null, null, null, isDay),
                days ?? [], []),
            Noon, null);

    private static DailyForecast Day(string date, string rise, string set) =>
        new(DateOnly.Parse(date), 10, 2, 0, DateTimeOffset.Parse(rise), DateTimeOffset.Parse(set));

    // Every code in the table Core.WeatherCodes.
    [Theory]
    [InlineData(0, BackdropGroup.Clear)]
    [InlineData(1, BackdropGroup.Clear)]
    [InlineData(2, BackdropGroup.Clouds)]
    [InlineData(3, BackdropGroup.Clouds)]
    [InlineData(45, BackdropGroup.Fog)]
    [InlineData(48, BackdropGroup.Fog)]
    [InlineData(51, BackdropGroup.Rain)]
    [InlineData(53, BackdropGroup.Rain)]
    [InlineData(55, BackdropGroup.Rain)]
    [InlineData(56, BackdropGroup.Rain)]
    [InlineData(57, BackdropGroup.Rain)]
    [InlineData(61, BackdropGroup.Rain)]
    [InlineData(63, BackdropGroup.Rain)]
    [InlineData(65, BackdropGroup.Rain)]
    [InlineData(66, BackdropGroup.Rain)]
    [InlineData(67, BackdropGroup.Rain)]
    [InlineData(71, BackdropGroup.Snow)]
    [InlineData(73, BackdropGroup.Snow)]
    [InlineData(75, BackdropGroup.Snow)]
    [InlineData(77, BackdropGroup.Snow)]
    [InlineData(80, BackdropGroup.Rain)]
    [InlineData(81, BackdropGroup.Rain)]
    [InlineData(82, BackdropGroup.Rain)]
    [InlineData(85, BackdropGroup.Snow)]
    [InlineData(86, BackdropGroup.Snow)]
    [InlineData(95, BackdropGroup.Storm)]
    [InlineData(96, BackdropGroup.Storm)]
    [InlineData(97, BackdropGroup.Storm)]
    [InlineData(99, BackdropGroup.Storm)]
    public void Every_wmo_code_maps_to_its_group(int code, BackdropGroup group) =>
        Assert.Equal(group, WeatherBackdrop.GroupFor(code));

    [Theory]
    [InlineData(40)]
    [InlineData(50)]
    [InlineData(100)]
    [InlineData(-1)]
    public void Unknown_code_has_no_group_so_default_background(int code)
    {
        Assert.Null(WeatherBackdrop.GroupFor(code));
        Assert.Null(WeatherBackdrop.For(Result(code, true)));
    }

    [Fact]
    public void Every_code_in_the_description_table_has_a_group() =>
        Assert.All(Enumerable.Range(0, 100).Where(c => WeatherCodes.Describe(c, UiLanguage.English) != "Unknown"),
            c => Assert.NotNull(WeatherBackdrop.GroupFor(c)));

    [Fact]
    public void No_data_means_default_background()
    {
        Assert.Null(WeatherBackdrop.For(null));
        Assert.Null(WeatherBackdrop.For(new PlaceWeatherResult("p", Freshness.NoData, null, null, null)));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Is_day_flag_of_open_meteo_decides_day_or_night(bool isDay, bool night) =>
        Assert.Equal(new Backdrop(BackdropGroup.Clear, night), WeatherBackdrop.For(Result(0, isDay)));

    [Theory]
    // Sunrise 06:50, sunset 16:35 (time of the place, +09:00).
    [InlineData("2026-12-24T12:00:00+09:00", false)]
    [InlineData("2026-12-24T06:49:00+09:00", true)]
    [InlineData("2026-12-24T16:35:00+09:00", true)]
    [InlineData("2026-12-24T22:00:00+09:00", true)]
    public void Missing_is_day_falls_back_to_sunrise_sunset_of_the_place(string observed, bool night)
    {
        var day = Day("2026-12-24", "2026-12-24T06:50:00+09:00", "2026-12-24T16:35:00+09:00");
        Assert.Equal(night, WeatherBackdrop.For(Result(2, null, DateTimeOffset.Parse(observed), [day]))!.IsNight);
    }

    [Fact]
    public void Sunrise_sunset_uses_the_place_date_not_another_day()
    {
        // Only another day available (old cache): the sun of another day is not borrowed -> unknown -> day.
        var other = Day("2026-12-20", "2026-12-20T06:48:00+09:00", "2026-12-20T16:33:00+09:00");
        Assert.False(WeatherBackdrop.For(Result(3, null, DateTimeOffset.Parse("2026-12-24T22:00:00+09:00"), [other]))!.IsNight);
    }

    // The icon of the current block follows the same rule as the backdrop when place data is available; otherwise -> flag of the model.
    [Fact]
    public void Icon_day_night_follows_the_backdrop_rule_when_place_data_exists()
    {
        var night = Result(0, isDay: false).Weather!;
        Assert.False(WeatherBackdrop.IconIsDay(night, fallback: true));
        Assert.True(WeatherBackdrop.IconIsDay(Result(0, isDay: true).Weather!, fallback: false));
        Assert.Null(WeatherBackdrop.IconIsDay(null, fallback: null));
        Assert.False(WeatherBackdrop.IconIsDay(null, fallback: false));
    }

    [Fact]
    public void Unknown_day_night_counts_as_day() =>
        Assert.False(WeatherBackdrop.For(Result(0, null))!.IsNight);

    [Theory]
    [InlineData(BackdropGroup.Clear, false, "quang-ngay")]
    [InlineData(BackdropGroup.Clear, true, "quang-dem")]
    [InlineData(BackdropGroup.Clouds, false, "may-ngay")]
    [InlineData(BackdropGroup.Fog, true, "suong-mu-dem")]
    [InlineData(BackdropGroup.Rain, false, "mua-ngay")]
    [InlineData(BackdropGroup.Snow, true, "tuyet-dem")]
    [InlineData(BackdropGroup.Storm, false, "dong-ngay")]
    public void Key_names_group_and_day_night(BackdropGroup group, bool night, string key) =>
        Assert.Equal(key, new Backdrop(group, night).Key);
}

// for the CLEAR DAY group: the scrim factor is computed from WCAG, not guessed.
public class BackdropStyleTests
{
    private static readonly BackdropStyle ClearDay = BackdropStyles.For(new Backdrop(BackdropGroup.Clear, false))!;

    // EVERY group has a backdrop, by day and by night.
    public static TheoryData<BackdropGroup, bool> AllBackdrops()
    {
        var data = new TheoryData<BackdropGroup, bool>();
        foreach (var b in Backdrop.All) data.Add(b.Group, b.IsNight);
        return data;
    }

    public static TheoryData<BackdropGroup> AllGroups() => new(Enum.GetValues<BackdropGroup>());

    [Fact]
    public void All_lists_every_group_day_and_night_once() =>
        Assert.Equal(Enum.GetValues<BackdropGroup>().Length * 2, Backdrop.All.Distinct().Count());

    [Theory]
    [MemberData(nameof(AllBackdrops))]
    public void Every_group_day_and_night_has_a_style(BackdropGroup group, bool night) =>
        Assert.NotNull(BackdropStyles.For(new Backdrop(group, night)));

    // R4: the text alpha is the MINIMUM (step 0.01) at which secondary text 0.85 on a card reaches the design threshold 4.55:1 (4.5 + render margin),
    // or the floor 0.15 when the backdrop is already dark enough.
    [Theory]
    [MemberData(nameof(AllBackdrops))]
    public void Every_style_scrim_is_the_minimum_that_keeps_subtle_text_readable(BackdropGroup group, bool night)
    {
        var style = BackdropStyles.For(new Backdrop(group, night))!;
        Assert.True(SubtleOnCard(style, style.TextScrim) >= BackdropStyles.DesignContrast, $"{group}/{night}: {SubtleOnCard(style, style.TextScrim):0.00}");
        if (style.TextScrim > BackdropStyles.MinScrim)
            Assert.True(SubtleOnCard(style, style.TextScrim - 0.01) < BackdropStyles.DesignContrast, $"{group}/{night}: alpha thua");
        else
            Assert.Equal(BackdropStyles.MinScrim, style.TextScrim);
    }

    // Main text (white, opacity 1) on a card and directly on the backdrop, for every group.
    [Theory]
    [MemberData(nameof(AllBackdrops))]
    public void Every_style_keeps_main_text_readable_on_card_and_on_bare_background(BackdropGroup group, bool night)
    {
        var style = BackdropStyles.For(new Backdrop(group, night))!;
        var bg = Contrast.Blend(Brightest(style), Rgb.Black, style.TextScrim);
        var card = Contrast.Blend(bg, Rgb.White, BackdropStyles.CardWhite);
        Assert.True(Contrast.Ratio(Rgb.White, card) >= 4.5, $"{group}/{night} the");
        Assert.True(Contrast.Ratio(Rgb.White, bg) >= 4.5, $"{group}/{night} nen");
    }

    [Theory]
    [MemberData(nameof(AllGroups))]
    public void Night_is_darker_than_day_for_the_same_group(BackdropGroup group)
    {
        var n = BackdropStyles.For(new Backdrop(group, true))!;
        var d = BackdropStyles.For(new Backdrop(group, false))!;
        Assert.True(Contrast.Luminance(n.Bottom) < Contrast.Luminance(d.Bottom));
        Assert.True(Contrast.Luminance(n.Top) < Contrast.Luminance(d.Top));
    }

    // R5: every texture shape is to the right of the text zone (left edge >= 1088); overflow to the right/top is allowed (clipped by the page).
    [Theory]
    [MemberData(nameof(AllBackdrops))]
    public void Every_highlight_shape_stays_right_of_the_text_zone(BackdropGroup group, bool night)
    {
        var style = BackdropStyles.For(new Backdrop(group, night))!;
        // 1208: the narrowest area that is still drawn; from 1350 on, clouds (width >= 160 px) are drawn - checks the texture too, not just the light layer.
        foreach (var (w, h) in new[] { (1800.0, 960.0), (1400.0, 700.0), (1350.0, 900.0), (1250.0, 900.0), (1208.0, 1200.0), (3840.0, 2160.0) })
        {
            var shapes = BackdropStyles.Highlights(style, w, h);
            Assert.NotEmpty(shapes);
            if (w >= 1350) Assert.True(shapes.Count > 1, $"{group}/{night} {w}: chi co lop sang");
            Assert.All(shapes, s => Assert.True(s.Left >= BackdropStyles.TextZoneWidth - 1e-9, $"{group}/{night} {s.Kind} left={s.Left}"));
            Assert.All(shapes, s => Assert.True(s.Left <= w));
        }
    }

    [Theory]
    [MemberData(nameof(AllBackdrops))]
    public void No_highlights_when_the_page_has_no_room_right_of_the_text(BackdropGroup group, bool night) =>
        Assert.Empty(BackdropStyles.Highlights(BackdropStyles.For(new Backdrop(group, night))!, 1088 + 119, 900));

    [Fact]
    public void Highlights_are_deterministic_for_the_same_size()
    {
        var style = BackdropStyles.For(new Backdrop(BackdropGroup.Snow, false))!;
        Assert.Equal(BackdropStyles.Highlights(style, 1700, 900), BackdropStyles.Highlights(style, 1700, 900), new ShapeComparer());
    }

    // The limit is an invariant of Highlights (no cutting at the end any more): on an 8K monitor still <= MaxShapes, and the moon is still there (drawn after the stars).
    [Fact]
    public void Shape_counts_are_capped_to_keep_the_page_light()
    {
        foreach (var b in Backdrop.All)
        {
            var shapes = BackdropStyles.Highlights(BackdropStyles.For(b)!, 7680, 4320);
            Assert.True(shapes.Count <= BackdropStyles.MaxShapes, b.Key);
            if (BackdropStyles.For(b)!.Motif == BackdropMotif.Moon)
                Assert.Equal(ShapeKind.Dot, shapes[^1].Kind); // the disk of the moon is the last shape
        }
    }

    // The snow density still has an effect at normal window sizes.
    [Fact]
    public void Snow_density_follows_window_size_below_the_cap()
    {
        var snow = BackdropStyles.For(new Backdrop(BackdropGroup.Snow, false))!;
        int small = BackdropStyles.Highlights(snow, 1500, 800).Count, large = BackdropStyles.Highlights(snow, 1800, 960).Count;
        Assert.True(small < large && large < BackdropStyles.MaxShapes, $"{small} {large}");
    }

    // The clear day shapes are exactly the original ones (waves, sun halo, 2 clouds x 3 circles).
    [Fact]
    public void Clear_day_highlights_match_the_accepted_bg1_layout()
    {
        var shapes = BackdropStyles.Highlights(ClearDay, 1743, 961);
        Assert.Equal(new[] { ShapeKind.LiftH, ShapeKind.Radial }.Concat(Enumerable.Repeat(ShapeKind.Radial, 6)), shapes.Select(s => s.Kind));
        var lift = shapes[0];
        Assert.Equal((1088.0, 0.0, 1743 - 1088.0, 961.0), (lift.X, lift.Y, lift.W, lift.H));
        Assert.Equal(0.14, lift.Stops[^1].Alpha);
        var sun = shapes[1];
        double r = Math.Min(0.6 * 961, 1743 - 1088);
        Assert.Equal((1743 - r, -r, 2 * r, 2 * r), (sun.X, sun.Y, sun.W, sun.H));
        Assert.Equal(new[] { 0.55, 0.22, 0.0 }, sun.Stops.Select(x => x.Alpha));
        // 2 clouds x 3 circles, numbers written by hand: width min(0.7 x 655, 460) = 458.5 and x 0.75, rows 0.58 / 0.78, offset 0.15 / 0.55, alpha 0.32.
        var puffs = new List<HighlightShape>();
        foreach (var (cw, cy, shift) in new[] { (458.5, 0.58 * 961, 0.15), (458.5 * 0.75, 0.78 * 961, 0.55) })
        {
            double left = 1088 + shift * (655 - cw), ch = cw * 0.38;
            foreach (var (x, y, sw, sh) in new[] { (0.0, 0.25, 0.55, 0.75), (0.25, 0.0, 0.5, 1.0), (0.45, 0.2, 0.55, 0.8) })
                puffs.Add(new(ShapeKind.Radial, left + x * cw, cy + y * ch, sw * cw, sh * ch, Rgb.White, [(0, 0.32), (1, 0)]));
        }
        Assert.Equal(puffs, shapes.Skip(2), new ShapeComparer());
    }

    private sealed class ShapeComparer : IEqualityComparer<HighlightShape>
    {
        // Compared field by field (records compare Stops by reference); coordinates with a tolerance of 1e-9.
        public bool Equals(HighlightShape? a, HighlightShape? b) =>
            a is not null && b is not null && a.Kind == b.Kind && a.Color == b.Color && Near(a.Thickness, b.Thickness)
            && Near(a.X, b.X) && Near(a.Y, b.Y) && Near(a.W, b.W) && Near(a.H, b.H)
            && a.Stops.Count == b.Stops.Count
            && a.Stops.Zip(b.Stops).All(p => Near(p.First.Offset, p.Second.Offset) && Near(p.First.Alpha, p.Second.Alpha));
        private static bool Near(double x, double y) => Math.Abs(x - y) < 1e-9;
        public int GetHashCode(HighlightShape s) => 0;
    }

    [Fact]
    public void Clear_day_uses_ref3_palette_and_planned_scrim()
    {
        Assert.Equal(new Rgb(0x2C, 0x66, 0xC4), ClearDay.Top);
        Assert.Equal(new Rgb(0x7D, 0xB3, 0xEC), ClearDay.Bottom);
        Assert.Equal(0.45, ClearDay.TextScrim);
    }

    // Brightest pixel of the text zone = the brighter end of the vertical gradient.
    private static Rgb Brightest(BackdropStyle s) =>
        Contrast.Luminance(s.Top) >= Contrast.Luminance(s.Bottom) ? s.Top : s.Bottom;

    private static double SubtleOnCard(BackdropStyle s, double scrim)
    {
        var bg = Contrast.Blend(Brightest(s), Rgb.Black, scrim);
        var card = Contrast.Blend(bg, Rgb.White, BackdropStyles.CardWhite);
        return Contrast.Ratio(Contrast.Blend(card, Rgb.White, BackdropStyles.SubtleTextOpacity), card);
    }

    [Fact]
    public void Subtle_text_on_card_reaches_wcag_aa_at_the_scrim_and_not_one_step_below()
    {
        Assert.True(SubtleOnCard(ClearDay, ClearDay.TextScrim) >= 4.5);
        Assert.True(SubtleOnCard(ClearDay, ClearDay.TextScrim - 0.01) < 4.5); // 0.45 is the minimum, with no surplus
    }

    [Fact]
    public void Main_and_large_text_also_pass_on_the_scrimmed_background()
    {
        var bg = Contrast.Blend(Brightest(ClearDay), Rgb.Black, ClearDay.TextScrim);
        var card = Contrast.Blend(bg, Rgb.White, BackdropStyles.CardWhite);
        Assert.True(Contrast.Ratio(Rgb.White, card) >= 4.5);
        Assert.True(Contrast.Ratio(Rgb.White, bg) >= 4.5);
    }

    [Fact]
    public void Subtle_text_opacity_is_at_least_085() =>
        Assert.True(BackdropStyles.SubtleTextOpacity >= 0.85);

    [Theory]
    [InlineData(0.6, 0.85)]
    [InlineData(0.75, 0.85)]
    [InlineData(0.9, 0.9)]
    [InlineData(1.0, 1.0)]
    public void Subtle_opacity_is_raised_only_when_backdrop_is_shown(double original, double withBackdrop)
    {
        Assert.Equal(withBackdrop, BackdropStyles.TextOpacity(original, backdrop: true));
        Assert.Equal(original, BackdropStyles.TextOpacity(original, backdrop: false));
    }

    [Theory]
    [InlineData(1600)]
    [InlineData(1300)]
    [InlineData(900)]
    public void Scrim_covers_text_zone_evenly_then_fades_to_40_percent_over_at_least_480px(double width)
    {
        var stops = BackdropStyles.ScrimStops(0.45, width);
        double end = stops.End;
        Assert.Equal((0.0, 0.45), (stops.Stops[0].Offset, stops.Stops[0].Alpha));
        Assert.Equal(0.45, stops.Stops[1].Alpha);
        Assert.Equal(BackdropStyles.TextZoneWidth, stops.Stops[1].Offset * end, 6);
        Assert.Equal(1.0, stops.Stops[2].Offset, 9);
        Assert.Equal(0.45 * 0.4, stops.Stops[2].Alpha, 9);
        Assert.True(end - BackdropStyles.TextZoneWidth >= 480);
        Assert.True(end >= width);
    }

    [Theory]
    [InlineData(1600, true)]
    [InlineData(1088 + 120, true)]
    [InlineData(1088 + 119, false)]
    [InlineData(900, false)]
    public void Highlights_live_only_right_of_the_text_zone(double width, bool shown)
    {
        var area = BackdropStyles.HighlightArea(width);
        Assert.Equal(shown, area is not null);
        if (area is { } a)
        {
            Assert.True(a.Left >= BackdropStyles.TextZoneWidth);
            Assert.Equal(width, a.Left + a.Width, 6);
        }
    }
}
