namespace LockscreenWeather.Core;

/// <summary>8-bit sRGB color.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static Rgb Black => new(0, 0, 0);
    public static Rgb White => new(255, 255, 255);

    public static Rgb Hex(uint rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}

/// <summary>WCAG 2.x contrast; colors are blended in sRGB like XAML does (Opacity / scrim). The measure for R4 (test).</summary>
public static class Contrast
{
    public static double Luminance(Rgb c) => 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);

    public static double Ratio(Rgb a, Rgb b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    /// <summary>Puts the color over on top of under with opacity alpha (0..1).</summary>
    public static Rgb Blend(Rgb under, Rgb over, double alpha) => new(
        Mix(under.R, over.R, alpha), Mix(under.G, over.G, alpha), Mix(under.B, over.B, alpha));

    private static byte Mix(byte a, byte b, double t) => (byte)Math.Round(a * (1 - t) + b * t);

    private static double Lin(byte v)
    {
        double c = v / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}

/// <summary>Kind of texture of 1 backdrop. Add new values at the END.</summary>
public enum BackdropMotif { Sun, Moon, Clouds, Rain, Storm, Snow, Fog }

/// <summary>
/// Palette of 1 backdrop: vertical gradient Top -> Bottom + text zone scrim text alpha + texture. Lift = maximum whiteness of
/// the "brighter to the right" layer; Dim = factor that dims the texture (night &lt; 1).
/// </summary>
public sealed record BackdropStyle(Rgb Top, Rgb Bottom, double TextScrim,
    BackdropMotif Motif = BackdropMotif.Sun, double Lift = 0.14, double Dim = 1.0);

/// <summary>Stop of the horizontal scrim (offset 0..1 on the segment 0 -> End px, black alpha).</summary>
public sealed record ScrimGradient(double End, IReadOnlyList<(double Offset, double Alpha)> Stops);

/// <summary>Area where bright texture may be drawn (px from the left edge of the page).</summary>
public readonly record struct HighlightRect(double Left, double Width)
{
    /// <summary>Right edge = page width.</summary>
    public double Right => Left + Width;
}

/// <summary>
/// LiftH: rectangle with a horizontal gradient left -> right (Stops). Radial: ellipse with a radial gradient from the center (Stops).
/// Line: straight streak from (X,Y) to (X+W, Y+H), 1 alpha. Dot: solid ellipse W x H, 1 alpha.
/// </summary>
public enum ShapeKind { LiftH, Radial, Line, Dot }

/// <summary>1 texture shape, coordinates in px from the top left corner of the page. The UI only turns it into XAML.</summary>
public sealed record HighlightShape(ShapeKind Kind, double X, double Y, double W, double H, Rgb Color,
    IReadOnlyList<(double Offset, double Alpha)> Stops, double Thickness = 0)
{
    /// <summary>True left edge (a Line streak may lean to the left).</summary>
    public double Left => Kind == ShapeKind.Line ? Math.Min(X, X + W) : X;
}

/// <summary>
/// text readability rules: secondary text >= 0.85; scrim from the left edge: constant alpha over the text zone 0..1088 px,
/// fading to 0.4 x alpha within >= 480 px; R4 alpha per group (minimum for 4.55:1 = 4.5 + render margin, floor 0.15; test);
/// R5 bright texture ONLY to the right of the text zone; bright groups (snow, fog) are dark on the left and get brighter to the right.
/// all 6 groups x day/night.
/// </summary>
public static class BackdropStyles
{
    /// <summary>Left margin 24 + MaxWidth 1040 + 24: all text of the page is inside this.</summary>
    public const double TextZoneWidth = 1088;
    public const double MinFade = 480;
    public const double FadeFloor = 0.4;
    public const double MinScrim = 0.15;
    /// <summary>
    /// DESIGN threshold when computing alpha (the acceptance threshold is still WCAG 4.5:1): a margin of 0.05 for render error. Measured on the real app:
    /// fog by day, model 4.50:1 -> rendered image 4.49:1.
    /// </summary>
    public const double DesignContrast = 4.55;
    public const double SubtleTextOpacity = 0.85;
    /// <summary>Chip/hour cards in the dark theme (CardBackgroundFillColorDefaultBrush) ~ 5 % white.</summary>
    public const double CardWhite = 0.05;
    /// <summary>Texture is drawn only when the part to the right of the text zone is at least this wide (otherwise it is left out, not squeezed into the text zone).</summary>
    public const double MinHighlightWidth = 120;
    /// <summary>Limit of shapes per backdrop (stars, rain, snow) - keeps the page light even on a 4K monitor. Invariant: Highlights never exceeds it.</summary>
    public const int MaxShapes = 320;

    // Snow/fog are dark on the left. alpha = the minimum at which secondary text 0.85
    // on a card reaches DesignContrast 4.55:1 (floor 0.15) - test Every_style_scrim_is_the_minimum_that_keeps_subtle_text_readable.
    private static readonly Dictionary<Backdrop, BackdropStyle> Styles = new()
    {
        // Original shapes of the clear day backdrop.
        [new(BackdropGroup.Clear, false)] = new(Rgb.Hex(0x2C66C4), Rgb.Hex(0x7DB3EC), 0.45, BackdropMotif.Sun, 0.14),
        [new(BackdropGroup.Clear, true)] = new(Rgb.Hex(0x081128), Rgb.Hex(0x1F2E58), 0.15, BackdropMotif.Moon, 0.06),
        [new(BackdropGroup.Clouds, false)] = new(Rgb.Hex(0x5A7594), Rgb.Hex(0x9AAFC6), 0.45, BackdropMotif.Clouds, 0.12),
        [new(BackdropGroup.Clouds, true)] = new(Rgb.Hex(0x1A2433), Rgb.Hex(0x38465A), 0.15, BackdropMotif.Clouds, 0.06, 0.6),
        [new(BackdropGroup.Rain, false)] = new(Rgb.Hex(0x26364A), Rgb.Hex(0x4A5F77), 0.15, BackdropMotif.Rain, 0.08),
        [new(BackdropGroup.Rain, true)] = new(Rgb.Hex(0x121B27), Rgb.Hex(0x2A3747), 0.15, BackdropMotif.Rain, 0.05, 0.6),
        [new(BackdropGroup.Storm, false)] = new(Rgb.Hex(0x1B1830), Rgb.Hex(0x3A3452), 0.15, BackdropMotif.Storm, 0.05),
        [new(BackdropGroup.Storm, true)] = new(Rgb.Hex(0x0F0D1C), Rgb.Hex(0x241F36), 0.15, BackdropMotif.Storm, 0.04, 0.7),
        [new(BackdropGroup.Snow, false)] = new(Rgb.Hex(0x5F7690), Rgb.Hex(0x93A8BE), 0.42, BackdropMotif.Snow, 0.30),
        [new(BackdropGroup.Snow, true)] = new(Rgb.Hex(0x2A3646), Rgb.Hex(0x4A5A6E), 0.15, BackdropMotif.Snow, 0.10, 0.7),
        [new(BackdropGroup.Fog, false)] = new(Rgb.Hex(0x55606B), Rgb.Hex(0x87909A), 0.33, BackdropMotif.Fog, 0.22),
        [new(BackdropGroup.Fog, true)] = new(Rgb.Hex(0x262B31), Rgb.Hex(0x40464E), 0.15, BackdropMotif.Fog, 0.08, 0.6),
    };

    public static BackdropStyle? For(Backdrop backdrop) => Styles.GetValueOrDefault(backdrop);

    /// <summary>R2: with a backdrop, secondary text (Opacity &lt; 0.85) is raised to 0.85; without a backdrop it stays as it is.</summary>
    public static double TextOpacity(double original, bool backdrop) =>
        backdrop ? Math.Max(original, SubtleTextOpacity) : original;

    /// <summary>R3: gradient segment 0 -> End (End >= page width and >= text zone + 480 px).</summary>
    public static ScrimGradient ScrimStops(double alpha, double width)
    {
        double end = Math.Max(width, TextZoneWidth + MinFade);
        return new ScrimGradient(end, [(0, alpha), (TextZoneWidth / end, alpha), (1, alpha * FadeFloor)]);
    }

    /// <summary>R5: texture area = the part to the right of the text zone; too narrow -> null (not drawn).</summary>
    public static HighlightRect? HighlightArea(double width) =>
        width - TextZoneWidth >= MinHighlightWidth ? new HighlightRect(TextZoneWidth, width - TextZoneWidth) : null;

    // ---- Texture: every shape has its left edge >= TextZoneWidth; overflow to the right/top is clipped by the page ----

    private static readonly Rgb Sunlight = Rgb.Hex(0xFFE2A0);
    private static readonly Rgb Moonlight = Rgb.Hex(0xC8D2FF);
    private static readonly Rgb MoonDisc = Rgb.Hex(0xEBEEFF);
    private static readonly Rgb RainColor = Rgb.Hex(0xC8DCFF);
    private static readonly Rgb StormGlow = Rgb.Hex(0x9678FF);

    /// <summary>Texture shapes for a page of w x h (px). Deterministic: same style + same size -> same result.</summary>
    public static IReadOnlyList<HighlightShape> Highlights(BackdropStyle style, double w, double h)
    {
        if (HighlightArea(w) is not { } area || h <= 0) return [];
        // w == area.Right from here on.
        var shapes = new List<HighlightShape>
        {
            // Brighter to the right.
            new(ShapeKind.LiftH, area.Left, 0, area.Width, h, Rgb.White, [(0, 0), (1, style.Lift)]),
        };
        var rnd = new Random(1 + (int)style.Motif); // deterministic per kind of texture
        double d = style.Dim;
        switch (style.Motif)
        {
            case BackdropMotif.Sun:
                // Keep the original layout exactly.
                double r = Math.Min(0.6 * h, area.Width);
                shapes.Add(new(ShapeKind.Radial, w - r, -r, 2 * r, 2 * r, Sunlight, [(0, 0.55), (0.35, 0.22), (1, 0)]));
                double cw = Math.Min(area.Width * 0.7, 460);
                if (cw >= 160)
                {
                    Cloud(shapes, area, cw, 0.58 * h, 0.15, 0.32);
                    Cloud(shapes, area, cw * 0.75, 0.78 * h, 0.55, 0.32);
                }
                break;

            case BackdropMotif.Moon:
                // Stars first (they are below the moon), leaving room for the 2 moon shapes drawn later.
                Dots(shapes, rnd, area, 0.8 * h, Budget(shapes, area.Width * h / 2600, reserve: 2), new(1, 2.5), new(0.35 * d, 0.8 * d));
                double mr = Math.Min(0.18 * h, area.Width / 2);
                double mx = w - mr - Math.Min(0.12 * area.Width, 120);
                mx = Math.Max(mx, area.Left + mr);
                shapes.Add(new(ShapeKind.Radial, mx - mr, 0.16 * h - mr, 2 * mr, 2 * mr, Moonlight, [(0, 0.18), (1, 0)]));
                double disc = Math.Min(56, mr * 0.6);
                shapes.Add(new(ShapeKind.Dot, mx - disc / 2, 0.16 * h - disc / 2, disc, disc, MoonDisc, [(0, 0.9)]));
                break;

            case BackdropMotif.Clouds:
                double cc = Math.Min(area.Width * 0.75, 520);
                if (cc >= 160)
                    foreach (var (row, shift) in new[] { (0.18, 0.6), (0.4, 0.1), (0.62, 0.8), (0.82, 0.35) })
                        Cloud(shapes, area, cc * (0.7 + 0.3 * shift), row * h, shift, 0.26 * d);
                break;

            case BackdropMotif.Rain:
                Streaks(shapes, rnd, area, h, Budget(shapes, area.Width * h / 2200), new(0.18 * d, 0.45 * d));
                break;

            case BackdropMotif.Storm:
                double gr = Math.Min(0.45 * h, area.Width);
                shapes.Add(new(ShapeKind.Radial, w - gr, -0.2 * gr, 2 * gr, 2 * gr, StormGlow, [(0, 0.30 * d), (1, 0)]));
                Streaks(shapes, rnd, area, h, Budget(shapes, area.Width * h / 3600), new(0.15 * d, 0.40 * d));
                break;

            case BackdropMotif.Snow:
                // Density /3000: size 1800 x 960 ~ 228 flakes, does not reach the limit.
                Dots(shapes, rnd, area, h, Budget(shapes, area.Width * h / 3000), new(1.5, 3.5), new(0.45 * d, 0.85 * d));
                break;

            case BackdropMotif.Fog:
                for (int i = 0; i < 6; i++)
                    shapes.Add(new(ShapeKind.Radial, area.Left, (0.12 + i * 0.14) * h, area.Width, 0.09 * h, Rgb.White,
                        [(0, 0.20 * d), (1, 0)]));
                break;
        }
        return shapes;
    }

    /// <summary>Number of shapes that may be added: by density, never over the MaxShapes limit (minus the room kept for shapes drawn later).</summary>
    private static int Budget(List<HighlightShape> shapes, double wanted, int reserve = 0) =>
        (int)Math.Max(0, Math.Min(wanted, MaxShapes - shapes.Count - reserve));

    private readonly record struct Span(double Min, double Max)
    {
        public double Pick(Random rnd) => Min + rnd.NextDouble() * (Max - Min);
    }

    // Soft cloud: 3 faded circles, fully inside [area.Left, area.Right].
    private static void Cloud(List<HighlightShape> shapes, HighlightRect area, double cw, double cy, double shift, double alpha)
    {
        double left = Math.Clamp(area.Left + shift * (area.Width - cw), area.Left, Math.Max(area.Left, area.Right - cw));
        double ch = cw * 0.38;
        foreach (var (x, y, sw, sh) in new[] { (0.0, 0.25, 0.55, 0.75), (0.25, 0.0, 0.5, 1.0), (0.45, 0.2, 0.55, 0.8) })
            shapes.Add(new(ShapeKind.Radial, left + x * cw, cy + y * ch, sw * cw, sh * ch, Rgb.White, [(0, alpha), (1, 0)]));
    }

    // White dots (stars, snow), n dots inside [area.Left, area.Right] x [0, maxY].
    private static void Dots(List<HighlightShape> shapes, Random rnd, HighlightRect area, double maxY, int n, Span size, Span alpha)
    {
        for (int i = 0; i < n; i++)
        {
            double s = size.Pick(rnd);
            double x = area.Left + rnd.NextDouble() * Math.Max(0, area.Width - s);
            shapes.Add(new(ShapeKind.Dot, x, rnd.NextDouble() * maxY, s, s, Rgb.White, [(0, alpha.Pick(rnd))]));
        }
    }

    // Rain streak leaning left (dx = -0.25 x length); its top corner is moved in by at least 8 px so that the left edge stays >= text zone.
    private static void Streaks(List<HighlightShape> shapes, Random rnd, HighlightRect area, double h, int n, Span alpha)
    {
        for (int i = 0; i < n; i++)
        {
            double len = 14 + rnd.NextDouble() * 16;
            double x = area.Left + 8 + rnd.NextDouble() * Math.Max(0, area.Width - 8);
            shapes.Add(new(ShapeKind.Line, x, rnd.NextDouble() * h, -0.25 * len, len, RainColor, [(0, alpha.Pick(rnd))], 1));
        }
    }
}
