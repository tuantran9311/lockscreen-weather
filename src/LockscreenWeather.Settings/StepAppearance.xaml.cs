using LockscreenWeather.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using static LockscreenWeather.Settings.L;

namespace LockscreenWeather.Settings;

/// <summary>Buoc 3 - NGOAI HINH cho dia diem dang chon. Doi num -> AppearanceChanged ngay (xem truoc doi tuc thi, chua luu).</summary>
public sealed partial class StepAppearance : UserControl
{
    // Thu tu nut radio = thu tu enum (Default, Accent, Good, Warning, Attention) / (Default, Small).
    private static readonly CardColor[] ColorOrder = Enum.GetValues<CardColor>();
    private static readonly CardTextSize[] SizeOrder = Enum.GetValues<CardTextSize>();

    private bool _syncing;
    private CardAppearance? _shown; // ngoai hinh dang hien: SelectionChanged tre luc nap (cung gia tri) khong phat su kien

    internal event Action<CardAppearance>? AppearanceChanged;
    internal event Action<CardAppearance>? ApplyToAllRequested;

    public StepAppearance()
    {
        InitializeComponent();
        EmptyNote.Text = T("Edit.AddFirst");
        ColorChoice.Header = T("Look.Color");
        foreach (var color in ColorOrder) ColorChoice.Items.Add(T("Look." + color));
        SizeChoice.Header = T("Look.Size");
        foreach (var size in SizeOrder) SizeChoice.Items.Add(T("Look." + size));
        BoldSwitch.Header = T("Look.Bold");
        BoldSwitch.OnContent = T("Look.On");
        BoldSwitch.OffContent = T("Look.Off");
        FontNote.Text = T("Look.FontNote");
        AlertNote.Text = T("Look.AlertNote");
        ApplyAll.Content = T("Look.ApplyAll");
        ColorChoice.SelectionChanged += (_, _) => Raise();
        SizeChoice.SelectionChanged += (_, _) => Raise();
        BoldSwitch.Toggled += (_, _) => Raise();
        ApplyAll.Click += (_, _) => { if (Current() is { } look) ApplyToAllRequested?.Invoke(look); };
        Show(null, null);
    }

    /// <summary>Hien num cua dia diem dang chon; null = chua co dia diem (buoc mo).</summary>
    internal void Show(string? placeName, CardAppearance? look)
    {
        _syncing = true;
        try
        {
            bool has = placeName is not null && look is not null;
            Title.Text = has ? T("Edit.StepFor", T("Edit.Step3"), placeName!) : T("Edit.Step3");
            EmptyNote.Visibility = has ? Visibility.Collapsed : Visibility.Visible;
            // IsEnabled (khong chi chan chuot): chua co dia diem thi ban phim cung khong doi duoc num.
            foreach (var control in new Control[] { ColorChoice, SizeChoice, BoldSwitch, ApplyAll }) control.IsEnabled = has;
            var l = look ?? CardAppearance.Default;
            _shown = has ? l : null;
            ColorChoice.SelectedIndex = Array.IndexOf(ColorOrder, l.Color);
            SizeChoice.SelectedIndex = Array.IndexOf(SizeOrder, l.Size);
            BoldSwitch.IsOn = l.Bold;
            UpdateSwatch(l.Color);
        }
        finally
        {
            _syncing = false;
        }
    }

    private CardAppearance? Current() =>
        ColorChoice.SelectedIndex < 0 || SizeChoice.SelectedIndex < 0
            ? null
            : new CardAppearance(ColorOrder[ColorChoice.SelectedIndex], SizeOrder[SizeChoice.SelectedIndex], BoldSwitch.IsOn);

    private void Raise()
    {
        if (Current() is not { } look) return;
        UpdateSwatch(look.Color);
        if (_syncing || _shown is null || look == _shown) return;
        _shown = look;
        AppearanceChanged?.Invoke(look);
    }

    // O mau = cung khoa mau + bang mau gan dung cua xem truoc (1 anh xa duy nhat trong Core).
    private void UpdateSwatch(CardColor color) =>
        Swatch.Background = new SolidColorBrush(UiKit.ToColor(CardPreview.Argb(CardPreview.ColorFor(color))));
}
