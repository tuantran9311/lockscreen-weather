using LockscreenWeather.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using static LockscreenWeather.Settings.L;

namespace LockscreenWeather.Settings;

/// <summary>
/// WEATHER screen.
/// - Shown at once: detail cache, or the widget cache if there is none (READ ONLY) - Core.WeatherScreenSource.Initial.
/// - Fetches by itself (1 place/request) when the detail cache is older than 15 minutes; Refresh is locked for 60 seconds; the page on screen
///   refreshes by itself every 30 minutes - Core.DetailFetchPolicy.
/// - A failed fetch does NOT blank the content on screen (WeatherScreenSource.AfterFetch), it only adds an InfoBar.
/// - The app only calls FetchDetailAsync (never RefreshAsync); every real HTTP request is counted in the handler DetailCallCountingHandler.
/// </summary>
public sealed partial class WeatherPage : UserControl
{
    private readonly JsonFileWeatherCache _widgetCache = new(Path.Combine(AppLog.Folder, "cache"));
    private readonly JsonFileWeatherCache _detailCache = new(Path.Combine(AppLog.Folder, "cache-detail"));
    private WeatherService _service;
    private (string Provider, string? Key) _source = (ProviderCatalog.OpenMeteo, null);
    private bool _sourceChanged;
    private readonly DetailFetchPolicy _policy = new(TimeProvider.System);
    private readonly DispatcherQueueTimer _timer;

    private IReadOnlyList<PlaceConfig> Places => _config.Places;
    private AppConfig _config = AppConfig.Empty;
    private PlaceConfig? _current;
    private PlaceWeatherResult? _shown;
    private CancellationTokenSource? _fetch; // running fetch (of _current); place changed -> cancelled
    private bool _syncingBar;
    private bool _backdropOn;            // a backdrop is on screen -> dark page + secondary text >= 0.85
    private string? _loggedBackdrop;
    private readonly List<(TextBlock Text, double Original)> _subtle; // secondary text in XAML + original opacity read from XAML

    /// <summary>Button "Open Edit widgets" on the empty screen.</summary>
    internal event Action? EditRequested;

    /// <summary>Button "Open Settings" when the selected source has no key yet.</summary>
    internal event Action? SettingsRequested;

    public WeatherPage()
    {
        InitializeComponent();
        PageTitle.Text = T("Weather.Title");
        EmptyText.Text = T("Weather.Empty");
        GoEditButton.Content = T("Weather.OpenEdit");
        RefreshLabel.Text = T("Weather.Refresh");
        RetryButton.Content = NoDataRetryButton.Content = T("Weather.Retry");
        NoDataSettingsButton.Content = T("Weather.OpenSettings");
        ChipHeader.Text = T("Weather.Details");
        SunHeader.Text = T("Weather.Sun");
        // Original opacity is read from XAML once.
        _subtle = new[] { UpdatedText, RefreshNote, CurrentSummary, ChipNote, HourNote, DayNote, Attribution }
            .Select(t => (t, t.Opacity)).ToList();
        _service = NewService();

        _timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _timer.Interval = DetailFetchPolicy.AutoRefreshWhileOpen;
        // Page on screen: refresh the viewed place every 30 minutes - not through the 15-minute threshold,
        // so that the real rhythm is exactly 30 minutes.
        _timer.Tick += (_, _) => { if (_current is { } p) _ = FetchAsync(p, "30-minutes"); };

        PlaceBar.SelectionChanged += (_, _) =>
        {
            if (_syncingBar || PlaceBar.SelectedItem?.Tag is not string id) return;
            if (Places.FirstOrDefault(p => p.Id == id) is { } place) Show(place);
        };
        RefreshButton.Click += (_, _) => Manual("refresh");
        // Try again (after an error) is not affected by the 60-second lock of Refresh - the lock only prevents double clicks on Refresh;
        // during a fetch, further clicks send no request (FetchAsync).
        RetryButton.Click += (_, _) => { if (_current is { } p) _ = FetchAsync(p, "retry"); };
        NoDataRetryButton.Click += (_, _) => { if (_current is { } p) _ = FetchAsync(p, "retry"); };
        NoDataSettingsButton.Click += (_, _) => SettingsRequested?.Invoke();
        GoEditButton.Click += (_, _) => EditRequested?.Invoke();
    }

    // The cache passed here is used only by RefreshAsync (which the app does NOT call): the detail cache is passed so that even a call by mistake
    // never writes to the widget cache of the provider.
    private WeatherService NewService() => AppProviders.Factory.Service(_source.Provider, _source.Key, _detailCache);

    private void UseSource(string provider)
    {
        var source = (provider, AppProviders.Factory.SavedKey(provider));
        if (source == _source) return;
        CancelFetch(); // a result of the old source must not overwrite the new source
        _source = source;
        _service = NewService();
        _sourceChanged = true;
    }

    // ---- Lifecycle: MainWindow calls these when entering / leaving the page ----

    /// <summary>Entering the page: reloads config.json (sees places just saved in Edit widgets), shows at once, fetches if old.</summary>
    internal void Activate()
    {
        LoadConfig();
        _syncingBar = true;
        try
        {
            PlaceBar.Items.Clear();
            foreach (var p in Places) PlaceBar.Items.Add(new SelectorBarItem { Text = p.DisplayName, Tag = p.Id });
        }
        finally { _syncingBar = false; }

        bool empty = Places.Count == 0;
        EmptyPanel.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        Body.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        if (empty)
        {
            CancelFetch();
            _current = null;
            _timer.Stop();
            ApplyBackdrop(null); // no places yet -> default backdrop
            return;
        }
        // Opening the app -> slot 0; returning to the page -> keep the viewed place if it still exists.
        Show(Places.FirstOrDefault(p => p.Id == _current?.Id) ?? Places[0]);
        _timer.Start();
    }

    /// <summary>Leaving the page: stops the 30-minute auto refresh (refreshes only while the page is on screen).</summary>
    internal void Deactivate() => _timer.Stop();

    /// <summary>Discards this page for good (language changed): a running fetch must not write anything more.</summary>
    internal void Close()
    {
        Deactivate();
        CancelFetch();
    }

    private void LoadConfig()
    {
        var (config, error) = ConfigFile.Read();
        _config = config ?? AppConfig.Empty;
        UseSource(_config.Provider);
        AppLog.Write(config is null ? $"weather: config not loaded ({SafeLog.WithoutQuoted(error?.ToString() ?? "no config.json")})" : $"weather: {Places.Count} places");
    }

    // The log contains only the slot number: names and ids of places are personal data of the user.
    private string Slot(PlaceConfig place) => "slot" + Places.ToList().FindIndex(p => p.Id == place.Id);

    // ---- Change place / fetch data ----

    private void Show(PlaceConfig place)
    {
        bool same = _current?.Id == place.Id;
        _current = place;
        _syncingBar = true;
        try { PlaceBar.SelectedItem = PlaceBar.Items.FirstOrDefault(i => i.Tag as string == place.Id); }
        finally { _syncingBar = false; }
        if (!same)
        {
            CancelFetch(); // a late result of the old place must not overwrite the new place
            _shown = WeatherScreenSource.Initial(place.Id, _detailCache, _widgetCache);
            RefreshNote.Visibility = Visibility.Collapsed;
            AppLog.Write($"weather: show {Slot(place)} data={_shown.Freshness}");
        }
        SafeRender();
        AutoFetch(place, same ? "return" : "open/switch");
    }

    private void AutoFetch(PlaceConfig place, string reason)
    {
        var cached = _detailCache.TryLoad(place.Id);
        bool due = _sourceChanged || _policy.ShouldAutoFetch(cached?.FetchedAt) || !ProviderCatalog.Matches(_source.Provider, cached?.Provider);
        _sourceChanged = false;
        if (due) _ = FetchAsync(place, reason);
    }

    private void Manual(string reason)
    {
        if (_current is not { } place) return;
        if (_fetch is not null) return; // fetching: further clicks send no new request
        if (!_policy.TryBeginManualRefresh(place.Id))
        {
            RefreshNote.Text = WeatherScreenText.ManualRefreshLocked(L.Language);
            RefreshNote.Visibility = Visibility.Visible;
            AppLog.Write($"weather: {reason} {Slot(place)} locked for 60 seconds");
            return;
        }
        RefreshNote.Visibility = Visibility.Collapsed;
        _ = FetchAsync(place, reason);
    }

    private async Task FetchAsync(PlaceConfig place, string reason)
    {
        if (_fetch is not null) return;
        var mine = new CancellationTokenSource();
        _fetch = mine;
        AppLog.Write($"weather: fetch details {Slot(place)} reason={reason}");
        try
        {
            Render();
            var result = await _service.FetchDetailAsync(place.ToPlace(), _detailCache, mine.Token);
            if (mine.IsCancellationRequested || _current?.Id != place.Id || _shown is null) return;
            _shown = WeatherScreenSource.AfterFetch(result, _shown);
            AppLog.Write($"weather: result {Slot(place)} {result.Freshness}/{result.Failure}" + (result.Error is null ? "" : $" ({result.Error})"));
        }
        catch (OperationCanceledException) when (mine.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            // Called fire-and-forget: errors outside the list of WeatherService (or drawing errors) must not be lost silently.
            // Log + keep the content on screen, the InfoBar reports the error.
            AppLog.Write($"weather: UNEXPECTED ERROR {Slot(place)}: {ex}");
            if (!mine.IsCancellationRequested && _current?.Id == place.Id && _shown is not null)
                _shown = WeatherScreenSource.AfterFetch(
                    // Separate label "App error" + Try again.
                    new PlaceWeatherResult(place.Id, Freshness.NoData, null, null, ex.Message, RefreshFailure.AppError), _shown);
        }
        finally
        {
            if (ReferenceEquals(_fetch, mine))
            {
                _fetch = null;
                SafeRender();
            }
            mine.Dispose();
        }
    }

    private void SafeRender()
    {
        try { Render(); }
        catch (Exception ex) { AppLog.Write($"weather: RENDER ERROR: {ex}"); }
    }

    private void CancelFetch()
    {
        var f = _fetch;
        _fetch = null;
        f?.Cancel();
    }

    // ---- Backdrop by condition ----

    // The choice of the backdrop is made in Core: no data / unknown code -> default backdrop, system theme.
    private void ApplyBackdrop(Backdrop? backdrop)
    {
        var style = backdrop is null ? null : BackdropStyles.For(backdrop);
        _backdropOn = style is not null;
        BackdropLayer.Show(style);
        RequestedTheme = _backdropOn ? ElementTheme.Dark : ElementTheme.Default;

        foreach (var (text, original) in _subtle) text.Opacity = SubtleOpacity(original);

        string log = $"{backdrop?.Key ?? "-"} drawn={(_backdropOn ? "yes" : "default")}";
        if (log != _loggedBackdrop)
        {
            _loggedBackdrop = log;
            AppLog.Write($"backdrop: {log}");
        }
    }

    // R2: secondary text is raised to >= 0.85 with a backdrop. Render calls ApplyBackdrop BEFORE building the chip/hour/day rows.
    private double SubtleOpacity(double original) => BackdropStyles.TextOpacity(original, _backdropOn);

    // Secondary text of the chip/hour/day rows built in code: same original opacity as XAML (resource SubtleText).
    private double RowSubtle => SubtleOpacity((double)Resources["SubtleText"]);

    // ---- Drawing: only assigns texts from WeatherScreen ----

    private void Render()
    {
        if (_current is null || _shown is null) return;
        bool loading = _fetch is not null;
        var s = WeatherScreenModel.Build(_shown, _current,
            // Texts of the screen follow the language of the app, not the separate language of the card.
            _config.DisplayFor(_current, L.System) with { Language = L.Language }, DateTimeOffset.Now, _config.RefreshInterval);
        // Before building the chip/hour/day rows: the opacity of secondary text depends on whether there is a backdrop.
        bool hasData = s.Status != ScreenStatus.NoData;
        ApplyBackdrop(hasData ? WeatherBackdrop.For(_shown) : null);

        Busy.IsActive = loading;
        UpdatedText.Text = WeatherScreenText.UpdatedLine(s, loading);

        StatusBar.IsOpen = s.Status is ScreenStatus.Stale or ScreenStatus.Offline or ScreenStatus.DataError or ScreenStatus.AppError;
        if (StatusBar.IsOpen)
        {
            StatusBar.Severity = s.Status is ScreenStatus.DataError or ScreenStatus.AppError ? InfoBarSeverity.Error : InfoBarSeverity.Warning;
            StatusBar.Title = s.StatusText ?? "";
            StatusBar.Message = s.ErrorDetail ?? "";
            // Try again only for network errors/timeout/5xx; hidden for data errors/4xx (another try costs 2.3 calls and fails again).
            RetryButton.Visibility = s.CanRetry ? Visibility.Visible : Visibility.Collapsed;
        }

        bool noData = s.Status == ScreenStatus.NoData;
        NoDataPanel.Visibility = noData ? Visibility.Visible : Visibility.Collapsed;
        if (noData)
        {
            NoDataText.Text = WeatherScreenText.NoDataLine(s, loading);
            NoDataDetail.Text = loading ? "" : s.ErrorDetail ?? "";
            NoDataSettingsButton.Visibility = !loading && _shown.Failure is RefreshFailure.MissingKey ? Visibility.Visible : Visibility.Collapsed;
            NoDataRetryButton.Visibility = !loading && s.CanRetry ? Visibility.Visible : Visibility.Collapsed;
        }

        RenderCurrent(s.Current);
        RenderAttribution(noData ? _source.Provider : _shown.Provider);
        Section(ChipSection, ChipNote, s.Chips.Count, loading, noData);
        Chips.Children.Clear();
        foreach (var chip in s.Chips) Chips.Children.Add(Chip(chip));
        Section(HourSection, HourNote, s.Hours.Count, loading, noData);
        HourHeader.Text = WeatherScreenText.HoursHeader(L.Language, s.Hours.Count);
        Hours.Children.Clear();
        foreach (var hour in s.Hours) Hours.Children.Add(HourColumn(hour));
        Section(DaySection, DayNote, s.Days.Count, loading, noData);
        DayHeader.Text = WeatherScreenText.DaysHeader(L.Language, s.Days.Count);
        RenderDays(s.Days);
        Section(SunSection, null, s.Sun is null ? 0 : 1, loading, noData);
        SunText.Text = s.Sun is { } sun ? WeatherScreenText.SunLine(L.Language, sun) : WeatherScreenText.Loading(L.Language);
    }

    // Credit follows the source of the DATA on screen, not the selected source.
    private void RenderAttribution(string? provider)
    {
        var info = ProviderCatalog.Get(provider);
        var link = new Hyperlink { NavigateUri = new Uri(info.AttributionUrl) };
        link.Inlines.Add(new Run { Text = info.Credit(L.Language) });
        Attribution.Inlines.Clear();
        Attribution.Inlines.Add(link);
    }

    // Part has data -> shown; none yet but fetching -> loading; otherwise -> hidden (nothing is made up).
    private static void Section(FrameworkElement section, TextBlock? note, int count, bool loading, bool noData)
    {
        section.Visibility = !noData && (count > 0 || loading) ? Visibility.Visible : Visibility.Collapsed;
        if (note is null) return;
        note.Text = WeatherScreenText.Loading(L.Language);
        note.Visibility = count == 0 && loading ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RenderCurrent(ScreenCurrent? c)
    {
        CurrentBlock.Visibility = c is null ? Visibility.Collapsed : Visibility.Visible;
        if (c is null) return;
        // Day/night from the same source as the backdrop (is_day -> sunrise/sunset of the place), so that icon and backdrop agree.
        bool? isDay = WeatherBackdrop.IconIsDay(_shown?.Weather, c.IsDay);
        CurrentIcon.Source = UiKit.Icon(WeatherIcons.ImageFor(c.WeatherCode, isDay));
        CurrentNumber.Text = c.Number;
        CurrentUnit.Text = c.Unit;
        CurrentCondition.Text = c.Condition;
        CurrentSummary.Text = c.Summary ?? "";
    }

    // Style by the theme of the page (XAML), not from Application.Current.Resources (application theme).
    private Border Card(UIElement child, Thickness padding) => new()
    {
        Child = child,
        Padding = padding,
        Style = (Style)Resources["WeatherCard"],
    };

    private UIElement Chip(ScreenChip chip)
    {
        var stack = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(new TextBlock { Text = chip.Label, Opacity = RowSubtle, FontSize = 12 });
        stack.Children.Add(new TextBlock { Text = chip.Value, FontSize = 16, TextTrimming = TextTrimming.CharacterEllipsis });
        var card = Card(stack, new Thickness(12, 6, 12, 6));
        card.Margin = new Thickness(0, 0, 8, 8);
        return card;
    }

    private UIElement HourColumn(ScreenHour h)
    {
        var stack = new StackPanel { Spacing = 4, Width = 64, HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(Centered(h.Label, 12, RowSubtle));
        stack.Children.Add(h.WeatherCode is { } code
            ? new Image { Source = UiKit.Icon(WeatherIcons.ImageFor(code, h.IsDay)), Width = 32, Height = 32 }
            : new Border { Width = 32, Height = 32 });
        stack.Children.Add(Centered(WeatherScreenText.OrDash(h.Temperature), 16, 1));
        stack.Children.Add(Centered(WeatherScreenText.Rain(h.Rain), 12, RowSubtle));
        return Card(stack, new Thickness(2, 8, 2, 8));
    }

    private static TextBlock Centered(string text, double size, double opacity) =>
        new() { Text = text, FontSize = size, Opacity = opacity, HorizontalAlignment = HorizontalAlignment.Center };

    private const double BarWidth = 180;

    private void RenderDays(IReadOnlyList<ScreenDay> days)
    {
        Days.Children.Clear();
        foreach (var d in days)
        {
            var row = new Grid { ColumnSpacing = 12, Padding = new Thickness(8, 6, 8, 6) };
            foreach (var w in new[] { 96.0, 32, 64, 44, BarWidth, 44 })
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) });

            Add(row, 0, new TextBlock { Text = d.Label, FontWeight = d.IsToday ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center });
            if (d.WeatherCode is { } code)
                Add(row, 1, new Image { Source = UiKit.Icon(WeatherIcons.ImageFor(code, true)), Width = 28, Height = 28 });
            Add(row, 2, new TextBlock { Text = WeatherScreenText.Rain(d.Rain), Opacity = RowSubtle, VerticalAlignment = VerticalAlignment.Center });
            Add(row, 3, new TextBlock { Text = WeatherScreenText.OrDash(d.Low), Opacity = RowSubtle, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center });
            Add(row, 4, RangeBar(d.BarStart, d.BarEnd));
            Add(row, 5, new TextBlock { Text = WeatherScreenText.OrDash(d.High), VerticalAlignment = VerticalAlignment.Center });
            Days.Children.Add(row);
        }
    }

    // Temperature range bar: position of low/high (0..1) relative to the min/max of all days on screen; high/low missing -> only the track is drawn.
    private FrameworkElement RangeBar(double? start, double? end)
    {
        var track = new Grid { Height = 6, VerticalAlignment = VerticalAlignment.Center, CornerRadius = new CornerRadius(3),
            Style = (Style)Resources["RangeTrack"] };
        if (start is { } a && end is { } b)
            track.Children.Add(new Border
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(a * BarWidth, 0, 0, 0),
                Width = Math.Max(6, (b - a) * BarWidth),
                CornerRadius = new CornerRadius(3),
                Style = (Style)Resources["RangeFill"],
            });
        return track;
    }

    private static void Add(Grid grid, int column, FrameworkElement element)
    {
        Grid.SetColumn(element, column);
        grid.Children.Add(element);
    }
}
