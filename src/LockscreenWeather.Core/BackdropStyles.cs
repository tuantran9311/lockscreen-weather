namespace LockscreenWeather.Core;

/// <summary>Mau sRGB 8 bit.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static Rgb Black => new(0, 0, 0);
    public static Rgb White => new(255, 255, 255);

    public static Rgb Hex(uint rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}

/// <summary>Tuong phan WCAG 2.x; tron mau trong sRGB nhu XAML (Opacity / lop phu). Thuoc do cho R4 (test).</summary>
public static class Contrast
{
    public static double Luminance(Rgb c) => 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);

    public static double Ratio(Rgb a, Rgb b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    /// <summary>Phu mau over len under voi do dac alpha (0..1).</summary>
    public static Rgb Blend(Rgb under, Rgb over, double alpha) => new(
        Mix(under.R, over.R, alpha), Mix(under.G, over.G, alpha), Mix(under.B, over.B, alpha));

    private static byte Mix(byte a, byte b, double t) => (byte)Math.Round(a * (1 - t) + b * t);

    private static double Lin(byte v)
    {
        double c = v / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}

/// <summary>Loai hoa tiet cua 1 nen. Gia tri moi them o CUOI.</summary>
public enum BackdropMotif { Sun, Moon, Clouds, Rain, Storm, Snow, Fog }

/// <summary>
/// Bang mau 1 nen: gradient doc Top -> Bottom + do phu vung chu alpha_chu + hoa tiet. Lift = do trang toi da cua
/// lop "sang dan sang phai"; Dim = he so do mo hoa tiet (dem &lt; 1).
/// </summary>
public sealed record BackdropStyle(Rgb Top, Rgb Bottom, double TextScrim,
    BackdropMotif Motif = BackdropMotif.Sun, double Lift = 0.14, double Dim = 1.0);

/// <summary>Diem dung cua lop phu ngang (offset 0..1 tren doan 0 -> End px, alpha den).</summary>
public sealed record ScrimGradient(double End, IReadOnlyList<(double Offset, double Alpha)> Stops);

/// <summary>Vung duoc ve hoa tiet sang (px tinh tu mep trai trang).</summary>
public readonly record struct HighlightRect(double Left, double Width)
{
    /// <summary>Mep phai = be ngang trang.</summary>
    public double Right => Left + Width;
}

/// <summary>
/// LiftH: chu nhat gradient ngang trai -> phai (Stops). Radial: elip gradient tron tu tam (Stops).
/// Line: vet thang tu (X,Y) toi (X+W, Y+H), 1 alpha. Dot: hinh tron dac W x H, 1 alpha.
/// </summary>
public enum ShapeKind { LiftH, Radial, Line, Dot }

/// <summary>1 hinh hoa tiet, toa do px tinh tu goc tren trai cua trang. UI chi dung lai thanh XAML.</summary>
public sealed record HighlightShape(ShapeKind Kind, double X, double Y, double W, double H, Rgb Color,
    IReadOnlyList<(double Offset, double Alpha)> Stops, double Thickness = 0)
{
    /// <summary>Mep trai thuc (vet Line co the nghieng sang trai).</summary>
    public double Left => Kind == ShapeKind.Line ? Math.Min(X, X + W) : X;
}

/// <summary>
/// quy tac doc duoc chu: chu phu >= 0.85; lop phu tu canh trai: deu alpha tren vung chu 0..1088 px,
/// mo dan ve 0,4 x alpha trong >= 480 px; R4 alpha theo nhom (toi thieu cho 4,55:1 = 4,5 + bien render, san 0,15; test);
/// R5 hoa tiet sang CHI ben phai vung chu; nhom sang (tuyet, suong mu) toi ben trai, sang dan sang phai.
/// du 6 nhom x ngay/dem.
/// </summary>
public static class BackdropStyles
{
    /// <summary>Le trai 24 + MaxWidth 1040 + 24: moi chu cua trang nam trong day.</summary>
    public const double TextZoneWidth = 1088;
    public const double MinFade = 480;
    public const double FadeFloor = 0.4;
    public const double MinScrim = 0.15;
    /// <summary>
    /// Nguong THIET KE khi tinh alpha (nguong nghiem thu van la WCAG 4,5:1): bien 0,05 cho sai so render. Do tren app that:
    /// suong mu ngay mo hinh 4,50:1 -> anh render 4,49:1.
    /// </summary>
    public const double DesignContrast = 4.55;
    public const double SubtleTextOpacity = 0.85;
    /// <summary>The chip/gio giao dien toi (CardBackgroundFillColorDefaultBrush) ~ 5 % trang.</summary>
    public const double CardWhite = 0.05;
    /// <summary>Hoa tiet chi ve khi phan ben phai vung chu rong it nhat chung nay (nho hon thi bo, khong ep vao vung chu).</summary>
    public const double MinHighlightWidth = 120;
    /// <summary>Tran so hinh moi nen (sao, mua, tuyet) - trang nhe ca o man 4K. Bat bien: Highlights khong vuot.</summary>
    public const int MaxShapes = 320;

    // Tuyet/suong mu toi ben trai. alpha = muc toi thieu cho chu phu 0,85
    // tren the dat DesignContrast 4,55:1 (san 0,15) - test Every_style_scrim_is_the_minimum_that_keeps_subtle_text_readable.
    private static readonly Dictionary<Backdrop, BackdropStyle> Styles = new()
    {
        // Hinh goc cua nen quang ngay.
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

    /// <summary>R2: khi co nen, chu phu (Opacity &lt; 0.85) nang len 0.85; khong co nen giu nguyen.</summary>
    public static double TextOpacity(double original, bool backdrop) =>
        backdrop ? Math.Max(original, SubtleTextOpacity) : original;

    /// <summary>R3: doan gradient 0 -> End (End >= be ngang trang va >= vung chu + 480 px).</summary>
    public static ScrimGradient ScrimStops(double alpha, double width)
    {
        double end = Math.Max(width, TextZoneWidth + MinFade);
        return new ScrimGradient(end, [(0, alpha), (TextZoneWidth / end, alpha), (1, alpha * FadeFloor)]);
    }

    /// <summary>R5: vung hoa tiet = phan ben phai vung chu; hep qua -> null (khong ve).</summary>
    public static HighlightRect? HighlightArea(double width) =>
        width - TextZoneWidth >= MinHighlightWidth ? new HighlightRect(TextZoneWidth, width - TextZoneWidth) : null;

    // ---- Hoa tiet: moi hinh co mep trai >= TextZoneWidth; tran phai/tren duoc trang cat ----

    private static readonly Rgb Sunlight = Rgb.Hex(0xFFE2A0);
    private static readonly Rgb Moonlight = Rgb.Hex(0xC8D2FF);
    private static readonly Rgb MoonDisc = Rgb.Hex(0xEBEEFF);
    private static readonly Rgb RainColor = Rgb.Hex(0xC8DCFF);
    private static readonly Rgb StormGlow = Rgb.Hex(0x9678FF);

    /// <summary>Hinh hoa tiet cho trang w x h (px). Tat dinh: cung style + cung co -> cung ket qua.</summary>
    public static IReadOnlyList<HighlightShape> Highlights(BackdropStyle style, double w, double h)
    {
        if (HighlightArea(w) is not { } area || h <= 0) return [];
        // w == area.Right tu day.
        var shapes = new List<HighlightShape>
        {
            // Sang dan sang phai.
            new(ShapeKind.LiftH, area.Left, 0, area.Width, h, Rgb.White, [(0, 0), (1, style.Lift)]),
        };
        var rnd = new Random(1 + (int)style.Motif); // tat dinh theo loai hoa tiet
        double d = style.Dim;
        switch (style.Motif)
        {
            case BackdropMotif.Sun:
                // Giu dung bo cuc goc.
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
                // Sao truoc (nam duoi trang), chua cho 2 hinh trang ve sau.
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
                // Mat do /3000: co 1800 x 960 ~ 228 bong, chua cham tran.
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

    /// <summary>So hinh duoc them: theo mat do, khong vuot tran MaxShapes (tru phan chua cho hinh ve sau).</summary>
    private static int Budget(List<HighlightShape> shapes, double wanted, int reserve = 0) =>
        (int)Math.Max(0, Math.Min(wanted, MaxShapes - shapes.Count - reserve));

    private readonly record struct Span(double Min, double Max)
    {
        public double Pick(Random rnd) => Min + rnd.NextDouble() * (Max - Min);
    }

    // Dam may mem: 3 vong tron mo, nam tron trong [area.Left, area.Right].
    private static void Cloud(List<HighlightShape> shapes, HighlightRect area, double cw, double cy, double shift, double alpha)
    {
        double left = Math.Clamp(area.Left + shift * (area.Width - cw), area.Left, Math.Max(area.Left, area.Right - cw));
        double ch = cw * 0.38;
        foreach (var (x, y, sw, sh) in new[] { (0.0, 0.25, 0.55, 0.75), (0.25, 0.0, 0.5, 1.0), (0.45, 0.2, 0.55, 0.8) })
            shapes.Add(new(ShapeKind.Radial, left + x * cw, cy + y * ch, sw * cw, sh * ch, Rgb.White, [(0, alpha), (1, 0)]));
    }

    // Cham tron trang (sao, tuyet), n cham trong [area.Left, area.Right] x [0, maxY].
    private static void Dots(List<HighlightShape> shapes, Random rnd, HighlightRect area, double maxY, int n, Span size, Span alpha)
    {
        for (int i = 0; i < n; i++)
        {
            double s = size.Pick(rnd);
            double x = area.Left + rnd.NextDouble() * Math.Max(0, area.Width - s);
            shapes.Add(new(ShapeKind.Dot, x, rnd.NextDouble() * maxY, s, s, Rgb.White, [(0, alpha.Pick(rnd))]));
        }
    }

    // Vet mua nghieng trai (dx = -0,25 x dai); goc tren lui vao it nhat 8 px de mep trai van >= vung chu.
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
