using LockscreenWeather.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace LockscreenWeather.Settings;

/// <summary>
/// Backdrop of the Weather screen. Stays still behind the ScrollViewer of the page.
/// Each layer: vertical gradient -> texture -> black scrim from the left edge.
/// All numbers and shapes come from Core.BackdropStyles (tested); this class only turns them into XAML.
/// Changing the backdrop:
/// - backdrop -> other backdrop (place / group changed): cross-fade ~300 ms, the new layer fades in ON TOP of the old one, which is removed afterwards.
///   The page keeps the dark theme at both ends, so the text is always readable.
/// - default &lt;-> backdrop: changes AT ONCE, together with the theme of the page - a fade here would put dark text on a dark backdrop
///   (or the reverse) during the change when Windows uses the light theme.
/// - Backdrop changed during a fade, or window resized: the running fade is finished at once, then the change continues.
/// Same style -> not rebuilt.
/// </summary>
public sealed class BackdropView : Grid
{
    private static readonly TimeSpan Fade = TimeSpan.FromMilliseconds(300);

    private Grid? _layer;          // layer on screen (the top one)
    private BackdropStyle? _style;
    private Storyboard? _fading;   // running fade (if any)

    public BackdropView()
    {
        IsHitTestVisible = false;
        SizeChanged += (_, e) =>
        {
            Clip = new RectangleGeometry { Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };
            // Resized: drop the old layer that is fading (it still has the old size), redraw the current layer in place.
            FinishFade();
            if (_layer is not null && _style is not null) Redraw(_layer, _style, e.NewSize);
        };
    }

    /// <summary>null -> default backdrop of the app.</summary>
    public void Show(BackdropStyle? style)
    {
        if (style == _style) return; // do not build the brush again on every Render
        FinishFade();
        _style = style;
        var old = _layer;
        _layer = null;
        if (style is null)
        {
            if (old is not null) Children.Remove(old);
            return;
        }

        var layer = new Grid { Opacity = old is null ? 1 : 0 };
        _layer = layer;
        Children.Add(layer);
        Redraw(layer, style, new Size(ActualWidth, ActualHeight));
        if (old is null) return;

        var anim = new DoubleAnimation { To = 1, Duration = Fade };
        Storyboard.SetTarget(anim, layer);
        Storyboard.SetTargetProperty(anim, "Opacity");
        var sb = new Storyboard();
        sb.Children.Add(anim);
        sb.Completed += (_, _) =>
        {
            if (_fading != sb) return; // already ended by FinishFade
            _fading = null;
            layer.Opacity = 1;
            Children.Remove(old);
        };
        _fading = sb;
        sb.Begin();
    }

    // Ends the running fade at once: only the current layer remains, at full opacity.
    private void FinishFade()
    {
        if (_fading is { } sb)
        {
            _fading = null;
            sb.Stop();
        }
        for (int i = Children.Count - 1; i >= 0; i--)
            if (Children[i] != _layer) Children.RemoveAt(i);
        if (_layer is not null) _layer.Opacity = 1;
    }

    private static void Redraw(Grid layer, BackdropStyle s, Size size)
    {
        layer.Children.Clear();
        double w = size.Width, h = size.Height;
        if (w <= 0 || h <= 0) return;

        var top = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        top.GradientStops.Add(Stop(s.Top, 1, 0));
        top.GradientStops.Add(Stop(s.Bottom, 1, 1));
        layer.Children.Add(new Rectangle { Fill = top });

        var canvas = new Canvas();
        foreach (var shape in BackdropStyles.Highlights(s, w, h)) canvas.Children.Add(Build(shape));
        layer.Children.Add(canvas);

        var g = BackdropStyles.ScrimStops(s.TextScrim, w);
        var scrim = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = new Point(0, 0),
            EndPoint = new Point(g.End, 0),
        };
        foreach (var (offset, alpha) in g.Stops) scrim.GradientStops.Add(Stop(Rgb.Black, alpha, offset));
        layer.Children.Add(new Rectangle { Fill = scrim });
    }

    private static UIElement Build(HighlightShape s)
    {
        if (s.Kind == ShapeKind.Line)
            return new Line
            {
                X1 = s.X, Y1 = s.Y, X2 = s.X + s.W, Y2 = s.Y + s.H,
                StrokeThickness = s.Thickness,
                Stroke = new SolidColorBrush(ToColor(s.Color, s.Stops[0].Alpha)),
            };

        Shape element = s.Kind switch
        {
            ShapeKind.LiftH => new Rectangle { Fill = Horizontal(s) },
            ShapeKind.Radial => new Ellipse { Fill = Radial(s) },
            _ => new Ellipse { Fill = new SolidColorBrush(ToColor(s.Color, s.Stops[0].Alpha)) },
        };
        element.Width = s.W;
        element.Height = s.H;
        Canvas.SetLeft(element, s.X);
        Canvas.SetTop(element, s.Y);
        return element;
    }

    private static Brush Horizontal(HighlightShape s)
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        foreach (var (offset, alpha) in s.Stops) b.GradientStops.Add(Stop(s.Color, alpha, offset));
        return b;
    }

    private static Brush Radial(HighlightShape s)
    {
        var b = new RadialGradientBrush();
        foreach (var (offset, alpha) in s.Stops) b.GradientStops.Add(Stop(s.Color, alpha, offset));
        return b;
    }

    private static GradientStop Stop(Rgb c, double alpha, double offset) => new() { Color = ToColor(c, alpha), Offset = offset };

    private static Color ToColor(Rgb c, double alpha) => Color.FromArgb((byte)Math.Round(alpha * 255), c.R, c.G, c.B);
}
