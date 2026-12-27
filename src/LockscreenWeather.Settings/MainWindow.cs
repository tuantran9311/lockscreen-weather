using LockscreenWeather.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static LockscreenWeather.Settings.L;

namespace LockscreenWeather.Settings;

/// <summary>
/// NavigationView shell: WEATHER, EDIT WIDGETS, SETTINGS.
/// Opening the app -> Weather; no places yet -> Edit widgets. Language changed -> all 3 pages are built again.
/// </summary>
internal sealed class MainWindow : Window
{
    private WeatherPage _weather = null!;
    private EditWidgetPage _edit = null!;
    private SettingsPage _settings = null!;

    public MainWindow()
    {
        Title = "Lockscreen Weather";
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1200, 1000));
        var config = ConfigFile.Read().Config;
        Use(config);
        Build(previousEdit: null, openSettings: false);
        ApplyTheme(config?.Theme ?? AppTheme.System);
    }

    private void Build(EditWidgetPage? previousEdit, bool openSettings)
    {
        _weather = new WeatherPage();
        _edit = new EditWidgetPage(previousEdit);
        _settings = new SettingsPage();

        var weatherItem = new NavigationViewItem { Content = T("Weather.Title"), Icon = new SymbolIcon(Symbol.World), Tag = "weather" };
        var editItem = new NavigationViewItem { Content = T("Edit.Title"), Icon = new SymbolIcon(Symbol.Edit), Tag = "edit" };
        var nav = new NavigationView
        {
            IsSettingsVisible = true,
            IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed,
            PaneDisplayMode = NavigationViewPaneDisplayMode.Left,
            IsPaneOpen = false,
            Language = L.Language.Info().Code, // choose the right style of Chinese characters
        };
        nav.MenuItems.Add(weatherItem);
        nav.MenuItems.Add(editItem);
        // The built-in Settings item of WinUI follows the language of Windows: set it to the language of the app.
        nav.Loaded += (_, _) => { if (nav.SettingsItem is NavigationViewItem item) item.Content = T("Settings.Title"); };
        nav.SelectionChanged += (_, e) =>
        {
            string? tag = e.IsSettingsSelected ? "settings" : (e.SelectedItem as NavigationViewItem)?.Tag as string;
            nav.Content = tag switch { "edit" => _edit, "settings" => _settings, _ => (UIElement)_weather };
            AppLog.Write($"page: {tag}");
            // entering the Weather page -> reload the config (sees places just saved), show at once, fetch if old;
            // leaving the page -> stop the 30-minute auto refresh.
            // Entering Edit widgets -> read the status again (including today's app calls, which the Weather page has just increased).
            if (tag == "edit") { _weather.Deactivate(); _edit.RefreshSystem(); }
            else if (tag == "settings") { _weather.Deactivate(); _settings.Activate(); }
            else _weather.Activate();
        };
        _weather.SettingsRequested += () => nav.SelectedItem = nav.SettingsItem;
        _weather.EditRequested += () => nav.SelectedItem = editItem;
        _settings.ThemeChanged += ApplyTheme;
        // Leave the ComboBox event before removing the page that contains it.
        _settings.LanguageChanged += () => DispatcherQueue.TryEnqueue(() =>
        {
            _weather.Close();
            var theme = ((FrameworkElement)Content).RequestedTheme;
            Build(_edit, openSettings: true);
            ((FrameworkElement)Content).RequestedTheme = theme;
        });
        // Solid background in the theme color: the WinUI background is semi-transparent, without this layer the Light theme becomes gray/black.
        var root = (Grid)Microsoft.UI.Xaml.Markup.XamlReader.Load(
            "<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" Background=\"{ThemeResource SolidBackgroundFillColorBaseBrush}\" />");
        root.Children.Add(nav);
        Content = root;
        if (openSettings) nav.Loaded += (_, _) => nav.SelectedItem = nav.SettingsItem;
        else nav.SelectedItem = _edit.HasPlaces ? weatherItem : editItem;
    }

    private void ApplyTheme(AppTheme theme) => ((FrameworkElement)Content).RequestedTheme = theme switch
    {
        AppTheme.Light => ElementTheme.Light,
        AppTheme.Dark => ElementTheme.Dark,
        _ => ElementTheme.Default,
    };
}
