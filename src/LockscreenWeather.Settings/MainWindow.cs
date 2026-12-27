using LockscreenWeather.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static LockscreenWeather.Settings.L;

namespace LockscreenWeather.Settings;

/// <summary>
/// vo NavigationView: THOI TIET, CHINH SUA WIDGET, CAI DAT.
/// Mo app -> Thoi tiet; chua co dia diem -> Chinh sua widget. Doi ngon ngu -> dung lai ca 3 trang.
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
            Language = L.Language.Info().Code, // chon dung kieu chu Han
        };
        nav.MenuItems.Add(weatherItem);
        nav.MenuItems.Add(editItem);
        // Muc Cai dat co san cua WinUI theo ngon ngu Windows: dat lai theo ngon ngu app.
        nav.Loaded += (_, _) => { if (nav.SettingsItem is NavigationViewItem item) item.Content = T("Settings.Title"); };
        nav.SelectionChanged += (_, e) =>
        {
            string? tag = e.IsSettingsSelected ? "settings" : (e.SelectedItem as NavigationViewItem)?.Tag as string;
            nav.Content = tag switch { "edit" => _edit, "settings" => _settings, _ => (UIElement)_weather };
            AppLog.Write($"page: {tag}");
            // vao trang Thoi tiet -> nap lai config (thay dia diem vua Luu), hien ngay, tu lay neu cu;
            // roi trang -> dung tu lam moi 30 phut.
            // Vao Chinh sua widget -> doc lai trang thai (gom luot app hom nay vua tang o trang Thoi tiet).
            if (tag == "edit") { _weather.Deactivate(); _edit.RefreshSystem(); }
            else if (tag == "settings") { _weather.Deactivate(); _settings.Activate(); }
            else _weather.Activate();
        };
        _weather.SettingsRequested += () => nav.SelectedItem = nav.SettingsItem;
        _weather.EditRequested += () => nav.SelectedItem = editItem;
        _settings.ThemeChanged += ApplyTheme;
        // Ra khoi su kien cua ComboBox truoc khi bo trang chua no.
        _settings.LanguageChanged += () => DispatcherQueue.TryEnqueue(() =>
        {
            _weather.Close();
            var theme = ((FrameworkElement)Content).RequestedTheme;
            Build(_edit, openSettings: true);
            ((FrameworkElement)Content).RequestedTheme = theme;
        });
        // Nen dac theo giao dien: nen cua WinUI ban trong suot, thieu lop nay thi giao dien Sang bi xam/den.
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
