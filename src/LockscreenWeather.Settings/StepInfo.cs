using LockscreenWeather.Core;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml.Controls;
using static LockscreenWeather.Settings.L;
using static LockscreenWeather.Settings.UiKit;

namespace LockscreenWeather.Settings;

/// <summary>
/// Step 2 - INFORMATION for the selected place: condition as text + details in priority order (▲ ▼ + on/off),
/// items without room on the small card are marked with a warning.
/// </summary>
internal sealed class StepInfo : StackPanel
{
    // Details that can be chosen for the small card (supported core metrics). HF/DF do not fit size small -> not offered.
    private static readonly Metric[] DetailCatalog =
    [
        Metric.HighLow, Metric.PrecipitationChance, Metric.FeelsLike, Metric.Humidity,
        Metric.Wind, Metric.Pressure, Metric.UvIndex, Metric.SunriseSunset,
    ];

    private readonly EditorState _state;
    private readonly TextBlock _title = Header(T("Edit.Step2"));
    private readonly StackPanel _body = new() { Spacing = 8 };

    public StepInfo(EditorState state)
    {
        _state = state;
        Spacing = 8;
        Children.Add(_title);
        Children.Add(_body);
        _state.SelectionChanged += Render;
        _state.Changed += Render;
        Render();
    }

    private void Render()
    {
        _body.Children.Clear();
        int index = _state.SelectedIndex;
        if (_state.Selected is not { } place)
        {
            _title.Text = T("Edit.Step2");
            _body.Children.Add(Text(T("Edit.AddFirst"), subtle: true));
            Opacity = 0.6;
            return;
        }
        Opacity = 1;
        _title.Text = T("Edit.StepFor", T("Edit.Step2"), place.DisplayName);

        var condition = new CheckBox { Content = T("Edit.Condition"), IsChecked = place.Metrics.Contains(Metric.Condition) };
        condition.Click += (_, _) => SetMetrics(index, condition.IsChecked == true, OrderedDetails(_state.Places[index].Config));
        _body.Children.Add(condition);

        _body.Children.Add(Text(T("Edit.DetailNote", CardFormatter.MaxSmallDetails), subtle: true, wrap: true));

        var order = OrderedDetails(place);
        var plan = CardFormatter.PlanDetails(place.Metrics);
        for (int k = 0; k < order.Count; k++)
        {
            var (metric, enabled) = order[k];
            int pos = k;
            var box = new CheckBox { Content = T("Metric." + metric), IsChecked = enabled, MinWidth = 230 };
            box.Click += (_, _) =>
            {
                var list = OrderedDetails(_state.Places[index].Config);
                list[pos] = (metric, box.IsChecked == true);
                SetMetrics(index, _state.Places[index].Config.Metrics.Contains(Metric.Condition), list);
            };
            var moveUp = new Button { Content = "▲", IsEnabled = pos > 0 };
            moveUp.Click += (_, _) => SwapDetail(index, pos, pos - 1);
            var moveDown = new Button { Content = "▼", IsEnabled = pos < order.Count - 1 };
            moveDown.Click += (_, _) => SwapDetail(index, pos, pos + 1);

            var note = Text("");
            if (enabled && plan.Shown.Contains(metric))
            {
                note.Text = T("Edit.Shown", plan.Shown.ToList().IndexOf(metric) + 1);
                note.Foreground = OkBrush;
            }
            else if (enabled)
            {
                note.Text = T("Edit.NoRoom");
                note.Foreground = WarnBrush;
                note.FontWeight = FontWeights.SemiBold;
            }
            _body.Children.Add(Row(box, moveUp, moveDown, note));
        }
    }

    /// <summary>Details in priority order: items that are on (order in Metrics) first, items that are off after them (catalog order).</summary>
    private static List<(Metric Metric, bool Enabled)> OrderedDetails(PlaceConfig place)
    {
        var enabled = place.Metrics.Where(DetailCatalog.Contains).ToList();
        return [.. enabled.Select(m => (m, true)),
                .. DetailCatalog.Where(m => !enabled.Contains(m)).Select(m => (m, false))];
    }

    private void SwapDetail(int index, int a, int b)
    {
        var list = OrderedDetails(_state.Places[index].Config);
        (list[a], list[b]) = (list[b], list[a]);
        SetMetrics(index, _state.Places[index].Config.Metrics.Contains(Metric.Condition), list);
    }

    // Stored Metrics = [T, C?, details that are on in priority order..., U]; items that are off are not stored (their order does not need to be kept).
    private void SetMetrics(int index, bool condition, List<(Metric Metric, bool Enabled)> details)
    {
        List<Metric> metrics = [Metric.Temperature];
        if (condition) metrics.Add(Metric.Condition);
        metrics.AddRange(details.Where(d => d.Enabled).Select(d => d.Metric));
        metrics.Add(Metric.UpdatedAt);
        _state.Update(index, _state.Places[index].Config with { Metrics = metrics });
    }
}
