using LockscreenWeather.Core;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using static LockscreenWeather.Settings.L;
using static LockscreenWeather.Settings.UiKit;

namespace LockscreenWeather.Settings;

/// <summary>
/// CARD PREVIEW: XAML simulation drawn from THE VERY card JSON of the formatter
/// The widget cache is READ only. It always says clearly that it is a simulation.
/// Updates at once while editing (no need to save).
/// </summary>
internal sealed class CardPreviewPanel : StackPanel
{
    private static readonly string CacheDir = Path.Combine(AppLog.Folder, "cache");
    private static readonly SolidColorBrush CardBackground = new(Windows.UI.Color.FromArgb(255, 32, 32, 36));

    private readonly EditorState _state;
    private readonly TextBlock _place = Text("", subtle: true, wrap: true);
    private readonly Border _frame = new()
    {
        Width = 300,
        MinHeight = 96,
        Padding = new Thickness(12),
        CornerRadius = new CornerRadius(8),
        Background = CardBackground,
        RequestedTheme = ElementTheme.Dark,
    };
    private readonly TextBlock _source = Text("", subtle: true, wrap: true);

    public CardPreviewPanel(EditorState state)
    {
        _state = state;
        Spacing = 8;
        Children.Add(Header(T("Preview.Title"), 16));
        Children.Add(_place);
        Children.Add(_frame);
        Children.Add(_source);
        Children.Add(new TextBlock { Text = T("Preview.Note"), FontStyle = Windows.UI.Text.FontStyle.Italic, Opacity = 0.75, TextWrapping = TextWrapping.Wrap });
        _state.SelectionChanged += Render;
        _state.Changed += Render;
        Render();
    }

    private void Render()
    {
        if (_state.Selected is not { } place)
        {
            _place.Text = T("Preview.Empty");
            _frame.Child = null;
            _source.Text = "";
            return;
        }
        _place.Text = T("Preview.Place", place.DisplayName, _state.SelectedIndex + 1);
        try
        {
            var stored = PlaceWeatherResult.FromStoredCache(place.Id, new JsonFileWeatherCache(CacheDir));
            var source = CardPreview.SourceFor(_state.CurrentConfig(), place, stored, L.System, DateTimeOffset.Now);
            _frame.Child = Build(CardPreview.Parse(source.Json));
            _source.Text = source.IsSample
                ? T("Preview.Sample")
                : T("Preview.Source", source.DataTime!.Value.ToLocalTime().ToString("HH:mm"));
        }
        catch (Exception ex) when (ex is FormatException or IOException or UnauthorizedAccessException)
        {
            _frame.Child = Text(T("Preview.Failed", ex.Message), wrap: true);
            _source.Text = "";
            AppLog.Write($"preview failed: {ex}");
        }
    }

    // ---- Mapping model -> XAML ----

    private static UIElement Build(PreviewCard card) => Stack(card.Body);

    private static StackPanel Stack(IReadOnlyList<PreviewElement> items)
    {
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        for (int i = 0; i < items.Count; i++)
        {
            var element = Element(items[i]);
            if (i > 0 && items[i] is PreviewText t) element.Margin = new Thickness(0, t.SpacingTop, 0, 0);
            panel.Children.Add(element);
        }
        return panel;
    }

    private static FrameworkElement Element(PreviewElement element) => element switch
    {
        PreviewRow row => Row(row),
        PreviewText text => TextBlockFor(text),
        PreviewImage image => ImageFor(image),
        PreviewUnsupported u => new TextBlock { Text = T("Preview.Unsupported", u.Type), FontSize = CardPreview.SmallPx, Opacity = 0.6 },
        _ => new TextBlock(),
    };

    private static Grid Row(PreviewRow row)
    {
        var grid = new Grid { ColumnSpacing = 8 };
        for (int i = 0; i < row.Columns.Count; i++)
        {
            var column = row.Columns[i];
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = column.Stretch ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            var stack = Stack(column.Items);
            Grid.SetColumn(stack, i);
            grid.Children.Add(stack);
        }
        return grid;
    }

    private static TextBlock TextBlockFor(PreviewText text)
    {
        var block = new TextBlock
        {
            TextAlignment = text.AlignRight ? TextAlignment.Right : TextAlignment.Left,
            HorizontalAlignment = text.AlignRight ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            TextWrapping = text.Wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = text.MaxLines ?? 0,
            // Line with a large font size: aligned by text line (large number + small "°C" on the same baseline, like the host).
            LineStackingStrategy = LineStackingStrategy.MaxHeight,
        };
        foreach (var r in text.Runs)
        {
            uint argb = CardPreview.Argb(r.Color);
            if (r.Subtle) argb = (argb & 0x00FFFFFF) | ((uint)Math.Round(((argb >> 24) & 0xFF) * CardPreview.SubtleOpacity) << 24);
            block.Inlines.Add(new Run
            {
                Text = r.Text,
                FontSize = r.FontSize,
                FontWeight = r.SemiBold ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = new SolidColorBrush(UiKit.ToColor(argb)),
            });
        }
        return block;
    }

    private static Image ImageFor(PreviewImage image)
    {
        var img = new Image { Source = UiKit.Bitmap(image.Png), Stretch = Stretch.Uniform };
        if (!double.IsNaN(image.Width)) img.Width = image.Width;
        if (!double.IsNaN(image.Height)) img.Height = image.Height;
        return img;
    }
}
