using System.Security.Cryptography;
using LockscreenWeather.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static LockscreenWeather.Settings.L;
using static LockscreenWeather.Settings.UiKit;

namespace LockscreenWeather.Settings;

/// <summary>
/// SETTINGS page. Every change is written at once (config.json; key -> provider-keys.dat, encrypted); the widget provider reloads through its watcher.
/// A stored key is never shown on screen again.
/// </summary>
internal sealed class SettingsPage : Grid
{
#if PREVIEW_PROVIDERS
    private const bool IncludeUnverified = true;
#else
    private const bool IncludeUnverified = false;
#endif
    // Neutral coordinates for testing a key: the user's places are not sent.
    private static readonly Place TestPlace = new("key-test", 51.4779, 0, "Europe/London");
    private static readonly int[] Minutes = [30, 45, 60];

    private readonly ProviderKeyStore _keys = new(Path.Combine(AppLog.Folder, ProviderKeyStore.FileName));
    private readonly TextBlock _status = Text("", wrap: true);
    private readonly StackPanel _choices = new() { Spacing = 10 };

    private readonly ComboBox _language = Combo(T("Settings.Language"),
        [T("Settings.LanguageAuto", L.System.Language.Info().NativeName), .. Languages.All.Select(l => l.NativeName)], 0);

    private readonly ComboBox _provider = new() { Header = T("Settings.Source"), MinWidth = 280 };
    private readonly TextBlock _unverified = Text("", wrap: true);
    private readonly StackPanel _keyPanel = new() { Spacing = 8 };
    private readonly PasswordBox _key = new() { Header = T("Settings.Key"), MinWidth = 420, MaxLength = ProviderKeyStore.MaxKeyLength, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly Button _save = new() { Content = T("Settings.SaveKey") };
    private readonly Button _test = new() { Content = T("Settings.TestKey") };
    private readonly Button _delete = new() { Content = T("Settings.DeleteKey") };
    private readonly TextBlock _keyStatus = Text("", wrap: true);
    private readonly TextBlock _keyNote = Text("", wrap: true);
    private readonly HyperlinkButton _keyLink = new();
    private readonly HyperlinkButton _signupLink = new() { Content = T("Settings.Signup") };
    private readonly TextBlock _info = Text("", wrap: true);

    private readonly ComboBox _theme = Combo(T("Settings.Theme"), [T("Settings.ThemeSystem"), T("Settings.ThemeLight"), T("Settings.ThemeDark")], 0);
    private readonly ComboBox _color = Combo(T("Look.Color"), [.. Enum.GetNames<CardColor>().Select(n => T("Look." + n))], 0);
    private readonly ComboBox _size = Combo(T("Look.Size"), [.. Enum.GetNames<CardTextSize>().Select(n => T("Look." + n))], 0);
    private readonly ToggleSwitch _bold = new() { Header = T("Look.Bold"), OnContent = T("Look.On"), OffContent = T("Look.Off") };

    private readonly ComboBox _interval = Combo(T("Settings.Interval"), [.. Minutes.Select(m => T("Settings.Minutes", m))], 0);
    private readonly TextBlock _estimate = Text("", subtle: true, wrap: true);

    private readonly ComboBox _temperature = UnitCombo("Temperature", "C", "F");
    private readonly ComboBox _wind = UnitCombo("Wind", Enum.GetNames<WindUnit>());
    private readonly ComboBox _pressure = UnitCombo("Pressure", Enum.GetNames<PressureUnit>());
    private readonly ComboBox _distance = UnitCombo("Distance", Enum.GetNames<DistanceUnit>());

    private IReadOnlyList<ProviderInfo> _items = [];
    private AppConfig _config = AppConfig.Empty;
    private bool _loading;

    internal event Action? LanguageChanged;
    internal event Action<AppTheme>? ThemeChanged;

    public SettingsPage()
    {
        _info.IsTextSelectionEnabled = true;
        _keyPanel.Children.Add(_key);
        _keyPanel.Children.Add(Row(_save, _test, _delete));
        _keyPanel.Children.Add(_keyStatus);

        Add(_language,
            Header(T("Settings.SourceGroup"), 18), _provider, _unverified, _keyPanel, _info, _keyNote, Row(_keyLink, _signupLink),
            Header(T("Settings.LookGroup"), 18), _theme, Text(T("Settings.NewPlaces"), subtle: true, wrap: true), _color, _size, _bold,
            Header(T("Settings.UpdateGroup"), 18), _interval, _estimate,
            Header(T("Settings.Units"), 18), Row(_temperature, _wind, _pressure, _distance));

        var panel = new StackPanel { Spacing = 10, Padding = new Thickness(24, 16, 24, 24), MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left };
        panel.Children.Add(Header(T("Settings.Title"), 24));
        panel.Children.Add(_status);
        panel.Children.Add(_choices);
        panel.Children.Add(About());
        Children.Add(new ScrollViewer { Content = panel });

        On(_language, () =>
        {
            int i = _language.SelectedIndex;
            Apply(c => c with { Language = i <= 0 ? null : Languages.All[i - 1].Language });
            var before = L.Language;
            Use(_config);
            if (L.Language != before) LanguageChanged?.Invoke();
        });
        On(_provider, () =>
        {
            _key.Password = "";
            _keyStatus.Text = "";
            Apply(c => c with { Provider = Selected.Id });
        });
        On(_theme, () =>
        {
            Apply(c => c with { Theme = (AppTheme)_theme.SelectedIndex });
            ThemeChanged?.Invoke(_config.Theme);
        });
        On(_color, ApplyLook);
        On(_size, ApplyLook);
        _bold.Toggled += (_, _) => { if (!_loading) ApplyLook(); };
        On(_interval, () => Apply(c => c with { RefreshInterval = TimeSpan.FromMinutes(Minutes[_interval.SelectedIndex]) }));
        On(_temperature, () => ApplyUnits(u => u with { Temperature = (TemperatureUnit)_temperature.SelectedIndex }));
        On(_wind, () => ApplyUnits(u => u with { Wind = (WindUnit)_wind.SelectedIndex }));
        On(_pressure, () => ApplyUnits(u => u with { Pressure = (PressureUnit)_pressure.SelectedIndex }));
        On(_distance, () => ApplyUnits(u => u with { Distance = (DistanceUnit)_distance.SelectedIndex }));

        _key.PasswordChanged += (_, _) => RenderKeyButtons();
        _save.Click += (_, _) => SaveKey();
        _delete.Click += (_, _) => WriteKey(null, T("Settings.KeyDeleted"));
        _test.Click += async (_, _) => await TestKeyAsync();
    }

    private void Add(params UIElement[] items)
    {
        foreach (var item in items) _choices.Children.Add(item);
    }

    private void On(ComboBox combo, Action changed) =>
        combo.SelectionChanged += (_, _) => { if (!_loading && combo.SelectedIndex >= 0) changed(); };

    // Order = enum order.
    private static ComboBox UnitCombo(string name, params string[] units) => Combo(T("Settings." + name), [.. units.Select(u => T("Unit." + u))], 0);

    private static UIElement About()
    {
        var logs = new Button { Content = T("Settings.OpenLogs") };
        logs.Click += async (_, _) =>
        {
            try { await Windows.System.Launcher.LaunchFolderPathAsync(AppLog.Folder); }
            catch (Exception ex) { AppLog.Write($"open log folder failed: {ex.GetType().Name} {ex.Message}"); }
        };
        var about = new StackPanel { Spacing = 10 };
        about.Children.Add(Header(T("Settings.About"), 18));
        about.Children.Add(Text("Lockscreen Weather · " + T("Settings.Version", AppLog.AppVersion)));
        about.Children.Add(Text(string.Join("\n", ProviderCatalog.Available(IncludeUnverified).Select(p => p.Credit(L.Language)).Append(ProviderCatalog.PlaceNamesCredit)), wrap: true));
        about.Children.Add(Text(T("Settings.License"), wrap: true));
        if (ProjectInfo.RepositoryUrl is { } url) about.Children.Add(new HyperlinkButton { Content = "GitHub", NavigateUri = new Uri(url) });
        about.Children.Add(logs);
        return about;
    }

    private ProviderInfo Selected => _provider.SelectedIndex is >= 0 and var i && i < _items.Count ? _items[i] : ProviderCatalog.Get(null);

    /// <summary>Entering the page: reads config.json again.</summary>
    internal void Activate()
    {
        _loading = true;
        try
        {
            _keyStatus.Text = "";
            _key.Password = "";
            var (config, error) = ConfigFile.Read();
            _config = config ?? AppConfig.Empty;
            _status.Text = error is null ? "" : T("Settings.ConfigBroken", error.In(L.Language));
            // Do not overwrite a broken file from here.
            foreach (var control in _choices.Children.OfType<StackPanel>().SelectMany(p => p.Children).Concat(_choices.Children).OfType<Control>())
                control.IsEnabled = error is null;

            // The selected source is always in the list, even if this version does not offer it for new selection.
            var items = ProviderCatalog.Available(IncludeUnverified).ToList();
            if (items.All(p => p.Id != _config.Provider)) items.Add(ProviderCatalog.Get(_config.Provider));
            _items = items;
            _provider.Items.Clear();
            foreach (var p in items) _provider.Items.Add(p.NeedsKey ? T("Settings.KeyRequired", p.Name) : p.Name);
            _provider.SelectedIndex = items.FindIndex(p => p.Id == _config.Provider);

            _language.SelectedIndex = _config.Language is { } l ? Languages.All.ToList().FindIndex(x => x.Language == l) + 1 : 0;
            _theme.SelectedIndex = (int)_config.Theme;
            var look = _config.DefaultAppearance ?? CardAppearance.Default;
            _color.SelectedIndex = (int)look.Color;
            _size.SelectedIndex = (int)look.Size;
            _bold.IsOn = look.Bold;
            // A file edited by hand may have another number of minutes: the nearest item is shown, written only when the user changes it.
            _interval.SelectedIndex = Array.IndexOf(Minutes, Minutes.MinBy(m => Math.Abs(m - _config.RefreshInterval.TotalMinutes)));
            var units = _config.Units ?? L.System.Units;
            _temperature.SelectedIndex = (int)units.Temperature;
            _wind.SelectedIndex = (int)units.Wind;
            _pressure.SelectedIndex = (int)units.Pressure;
            _distance.SelectedIndex = (int)units.Distance;
        }
        finally { _loading = false; }
        Render();
    }

    private void ApplyLook()
    {
        var look = new CardAppearance((CardColor)_color.SelectedIndex, (CardTextSize)_size.SelectedIndex, _bold.IsOn);
        Apply(c => c with { DefaultAppearance = look == CardAppearance.Default ? null : look });
    }

    private void ApplyUnits(Func<UnitSettings, UnitSettings> change) =>
        Apply(c => c with { Units = change(c.Units ?? L.System.Units) });

    // Read the file again right before writing: the Edit widgets page may have just saved places. Only the item just pressed is changed.
    private void Apply(Func<AppConfig, AppConfig> change)
    {
        var (current, error) = ConfigFile.Read();
        if (error is not null)
        {
            _status.Text = T("Settings.NotSaved", error.In(L.Language));
            return;
        }
        try
        {
            _config = change(current ?? AppConfig.Empty);
            _config.SaveTo(ConfigFile.Path);
            _status.Text = T("Settings.Saved", DateTime.Now.ToString("HH:mm:ss"));
            AppLog.Write($"settings: source={_config.Provider} interval={_config.RefreshInterval.TotalMinutes} min language={_config.Language?.ToString() ?? "auto"} theme={_config.Theme}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _status.Text = T("Settings.NotSaved", ex.Message);
        }
        Render();
    }

    private void Render()
    {
        var p = Selected;
        _keyPanel.Visibility = p.NeedsKey ? Visibility.Visible : Visibility.Collapsed;
        _info.Text = string.Join("\n", $"{p.Name} · {p.ApiBase}", p.About(L.Language), T("Settings.FreeLimit", p.FreeLimits(L.Language)),
            T("Settings.ForecastDays", Math.Min(p.DailyDays, WeatherService.DetailForecastDays)));
        string? note = p.KeyNote(L.Language);
        _keyNote.Text = note ?? "";
        SetWarn(_keyNote, p.Id == ProviderCatalog.OpenWeather);
        _keyNote.Visibility = note is null ? Visibility.Collapsed : Visibility.Visible;
        Link(_keyLink, p.KeyUrl, T("Settings.KeyLink", p.Name));
        Link(_signupLink, p.SignupUrl, null);
        _unverified.Text = !p.Verified ? T("Settings.Unverified") : IncludeUnverified ? "" : T("Settings.KeyedHidden");
        _unverified.Visibility = _unverified.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        var q = QuotaEstimate.For(_config);
        _estimate.Text = T("Settings.Estimate", q.CallsPerDay, q.BudgetPerDay) + (q.AboveSafeBudget ? " " + T("Settings.EstimateOver") : "");
        SetWarn(_estimate, q.AboveSafeBudget);
        RenderKeyButtons();
    }

    private static void Link(HyperlinkButton button, string? url, string? text)
    {
        button.Visibility = url is null ? Visibility.Collapsed : Visibility.Visible;
        if (url is null) return;
        button.NavigateUri = new Uri(url);
        if (text is not null) button.Content = text;
    }

    private void RenderKeyButtons()
    {
        bool saved = Selected.NeedsKey && _keys.Get(Selected.Id) is not null;
        bool typed = _key.Password.Length > 0;
        _key.PlaceholderText = T(saved ? "Settings.KeyHintSaved" : "Settings.KeyHintEmpty");
        _save.IsEnabled = typed;
        _test.IsEnabled = typed || saved;
        _delete.IsEnabled = saved;
    }

    private void SaveKey()
    {
        if (ProviderKeyStore.Normalize(_key.Password) is not { } key)
        {
            _keyStatus.Text = T("Settings.KeyBad");
            return;
        }
        WriteKey(key, T("Settings.KeySaved"));
    }

    private void WriteKey(string? key, string done)
    {
        try
        {
            _keys.Set(Selected.Id, key);
            _key.Password = "";
            _keyStatus.Text = done;
            AppLog.Write($"settings: key {(key is null ? "deleted" : "saved")} {Selected.Id}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            _keyStatus.Text = T("Settings.KeySaveFailed", ex.Message);
        }
        RenderKeyButtons();
    }

    private async Task TestKeyAsync()
    {
        var p = Selected;
        string? key = _key.Password.Length > 0 ? ProviderKeyStore.Normalize(_key.Password) : _keys.Get(p.Id);
        if (key is null)
        {
            _keyStatus.Text = T("Settings.KeyBad");
            return;
        }
        _test.IsEnabled = false;
        _keyStatus.Text = T("Settings.KeyTesting");
        string result;
        try { result = (await AppProviders.Factory.TestKeyAsync(p.Id, key, TestPlace))?.In(L.Language) ?? T("Settings.KeyOk"); }
        catch (Exception ex)
        {
            AppLog.Write($"settings: key test {p.Id} failed {ex.GetType().Name}");
            result = T("Settings.KeyTestFailed");
        }
        if (Selected.Id == p.Id) _keyStatus.Text = result;
        RenderKeyButtons();
    }
}
