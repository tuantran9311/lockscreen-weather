using System.Collections.ObjectModel;
using LockscreenWeather.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static LockscreenWeather.Settings.L;
using static LockscreenWeather.Settings.UiKit;

namespace LockscreenWeather.Settings;

/// <summary>1 place in the list.</summary>
internal sealed record PlaceItem(PlaceConfig Config)
{
    public override string ToString() =>
        $"{Config.DisplayName}   ({Config.Latitude:0.###}, {Config.Longitude:0.###}{(Config.TimeZone is null ? "" : " · " + Config.TimeZone)})";
}

/// <summary>
/// Shared state of the EDIT WIDGETS screen: list of places (order = widget slot) + selected place.
/// Steps 2 and 3 apply to the place selected in step 1. Every change -> Changed (preview + "not saved").
/// </summary>
internal sealed class EditorState
{
    public ObservableCollection<PlaceItem> Places { get; } = new();
    // Everything except the list of places is managed by the Settings page; kept here so that Save does not overwrite it.
    public AppConfig Globals { get; set; } = AppConfig.Empty;

    // Selection by place ID (not by index): drag and drop in a ListView = Remove + Insert, the index in between
    // is no longer right; the ID still points to the right place after it is inserted again.
    private string? _selectedId;

    /// <summary>1 element is being replaced (Update): the ListView drops the selection for a moment (-1) - not treated as a change of selection.</summary>
    public bool IsReplacing { get; private set; }

    /// <summary>The selected place changed (steps 2, 3 and the preview are redrawn).</summary>
    public event Action? SelectionChanged;

    /// <summary>The content of the places changed (add/delete/reorder/edit).</summary>
    public event Action? Changed;

    /// <summary>The structure of the list changed (add/delete/reorder) - does NOT include editing 1 place.</summary>
    public event Action? ListChanged;

    public EditorState() => Places.CollectionChanged += (_, _) =>
    {
        if (IsReplacing) return;
        ListChanged?.Invoke();
        Changed?.Invoke();
    };

    /// <summary>Index of the selected place; -1 if none is selected or the place is absent for a moment (between Remove and Insert during drag and drop).</summary>
    public int SelectedIndex
    {
        get => IndexOf(_selectedId);
        set
        {
            string? id = value >= 0 && value < Places.Count ? Places[value].Config.Id : null;
            if (id == _selectedId) return;
            _selectedId = id;
            SelectionChanged?.Invoke();
        }
    }

    private int IndexOf(string? id)
    {
        if (id is null) return -1;
        for (int i = 0; i < Places.Count; i++)
            if (Places[i].Config.Id == id) return i;
        return -1;
    }

    public PlaceConfig? Selected => SelectedIndex is int i and >= 0 ? Places[i].Config : null;

    /// <summary>
    /// Replaces the config of 1 place (keeps the selection). Raises Changed once. Config unchanged -> ignored: WinUI controls
    /// (RadioButtons/ComboBox) may raise SelectionChanged late while loading, which must not count as "unsaved changes".
    /// </summary>
    public void Update(int index, PlaceConfig config)
    {
        if (index < 0 || index >= Places.Count || Same(Places[index].Config, config)) return;
        IsReplacing = true;
        try { Places[index] = new PlaceItem(config); }
        finally { IsReplacing = false; }
        Changed?.Invoke();
    }

    // Records compare Metrics by reference: the content of the list is compared as well. Appearance null and Default (e.g. a config
    // edited by hand with "appearance": {}) are the same - both are written to the file in the same way (Serialize leaves out appearance when it is the default).
    private static bool Same(PlaceConfig a, PlaceConfig b)
    {
        static PlaceConfig Norm(PlaceConfig c) => c with { Appearance = c.Appearance == CardAppearance.Default ? null : c.Appearance };
        a = Norm(a);
        b = Norm(b);
        return a == b || (a with { Metrics = b.Metrics }) == b && a.Metrics.SequenceEqual(b.Metrics);
    }

    public AppConfig CurrentConfig() => Globals with { Places = Places.Select(p => p.Config).ToList() };
}

/// <summary>
/// EDIT WIDGETS screen: compact status, step bar, left column with 3 steps (scrolls),
/// right column with the preview (fixed; narrow window -> moves to the top of the left column), Save bar. Saving is explicit:
/// config.json is written once, the provider reloads it through its watcher.
/// </summary>
internal sealed class EditWidgetPage : Grid
{
    private static readonly string AssignmentsPath = Path.Combine(AppLog.Folder, "assignments.json");
    private static readonly string AppCallsPath = Path.Combine(AppLog.Folder, "app-calls.json");
    private const double NarrowWidth = 1000;
    private const int OpenMeteoDailyLimit = 10_000;

    private readonly EditorState _state = new();
    private readonly StepPlaces _places;
    private readonly StepInfo _info;
    private readonly StepAppearance _appearance = new();
    private readonly CardPreviewPanel _preview;

    private readonly TextBlock _summary = Text("", wrap: true);
    private readonly TextBlock _quotaDetail = Text("", subtle: true, wrap: true);
    private readonly TextBlock _assignments = Text("", subtle: true, wrap: true);
    private readonly Button _saveButton = new() { Content = T("Edit.Save"), IsEnabled = false };
    private readonly TextBlock _saveStatus = Text("", wrap: true);
    private readonly StackPanel _leftColumn = new() { Spacing = 14, Padding = new Thickness(0, 0, 16, 16) };
    private readonly Border _rightColumn = new() { Width = 356, Padding = new Thickness(8, 0, 16, 0) };
    private readonly StackPanel _previewSlotTop = new();
    private string? _loadError;
    private bool _narrow;

    public bool HasPlaces => _state.Places.Count > 0;

    private bool IsDirty => _saveButton.IsEnabled;

    /// <param name="previous">Old page (language changed): keeps unsaved changes.</param>
    public EditWidgetPage(EditWidgetPage? previous)
    {
        LoadConfig();
        if (previous is { IsDirty: true })
        {
            _state.Places.Clear();
            foreach (var p in previous._state.Places) _state.Places.Add(p);
        }
        _places = new StepPlaces(_state);
        _info = new StepInfo(_state);
        _preview = new CardPreviewPanel(_state);

        _state.Changed += () => { MarkDirty(); RefreshStatus(); };
        _state.ListChanged += RefreshSystem;
        _state.SelectionChanged += ShowAppearance;
        _state.Changed += ShowAppearance;
        _appearance.AppearanceChanged += look =>
        {
            if (_state.Selected is { } place)
                _state.Update(_state.SelectedIndex, place with { Appearance = Normalize(look) });
        };
        _appearance.ApplyToAllRequested += look =>
        {
            for (int i = 0; i < _state.Places.Count; i++)
                _state.Update(i, _state.Places[i].Config with { Appearance = Normalize(look) });
        };
        _saveButton.Click += (_, _) => Save();

        var refresh = new Button { Content = T("Edit.RefreshStatus") };
        refresh.Click += (_, _) => RefreshSystem();

        // ---- Top of the page: compact status + step bar ----
        var top = new StackPanel { Spacing = 6, Padding = new Thickness(24, 16, 24, 8) };
        top.Children.Add(Header(T("Edit.Title"), 24));
        top.Children.Add(_summary);
        top.Children.Add(_quotaDetail);
        top.Children.Add(refresh);
        top.Children.Add(StepBar());

        // ---- Left column: 3 steps ----
        _leftColumn.Children.Add(_previewSlotTop);
        _leftColumn.Children.Add(_places);
        _leftColumn.Children.Add(PinCluster());
        _leftColumn.Children.Add(_info);
        _leftColumn.Children.Add(_appearance);
        var leftScroll = new ScrollViewer { Content = _leftColumn, Padding = new Thickness(24, 0, 8, 0) };
        _rightColumn.Child = _preview;

        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        body.Children.Add(leftScroll);
        SetColumn(_rightColumn, 1);
        body.Children.Add(_rightColumn);

        // ---- Save bar ----
        var bottom = new StackPanel { Spacing = 4, Padding = new Thickness(24, 8, 24, 12) };
        bottom.Children.Add(Row(_saveButton, _saveStatus));
        bottom.Children.Add(Text(ProviderCatalog.Get(null).Attribution, subtle: true));

        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Children.Add(top);
        SetRow(body, 1);
        Children.Add(body);
        SetRow(bottom, 2);
        Children.Add(bottom);

        // The narrow threshold is computed from the window, not from the page (minus the NavigationView pane).
        SizeChanged += (_, e) => ApplyWidth(XamlRoot?.Size.Width ?? e.NewSize.Width);

        RefreshSystem();
        if (_state.Places.Count > 0) _state.SelectedIndex = Math.Max(0, previous is { IsDirty: true } ? previous._state.SelectedIndex : 0);
        ShowAppearance();
        _saveButton.IsEnabled = false;
        _saveStatus.Text = _loadError ?? "";
        if (previous is { IsDirty: true }) MarkDirty();
    }

    // null when equal to the default: the file of someone who never changed the appearance stays exactly the same ("appearance" is not written).
    private static CardAppearance? Normalize(CardAppearance look) => look == CardAppearance.Default ? null : look;

    private void ShowAppearance() =>
        _appearance.Show(_state.Selected?.DisplayName, _state.Selected?.EffectiveAppearance);

    // Group for assigning/pinning widgets (after the project, 0.4.3.0): table "widgets by slot" + button that opens Settings → Lock screen (moved from the top
    // of the page to here) + line "the app does not pin/unpin by itself". The button is always shown, even without any place.
    private UIElement PinCluster()
    {
        var launchStatus = Text("", wrap: true);
        var open = new Button { Content = T("Edit.OpenLock") };
        open.Click += async (_, _) =>
        {
            launchStatus.Text = "";
            bool ok;
            try { ok = await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:lockscreen")); }
            catch (Exception ex)
            {
                AppLog.Write($"opening ms-settings:lockscreen failed: {ex}");
                ok = false;
            }
            if (!ok) launchStatus.Text = T("Edit.OpenLockFailed");
        };
        var cluster = new StackPanel { Spacing = 6 };
        cluster.Children.Add(_assignments);
        cluster.Children.Add(open);
        cluster.Children.Add(launchStatus);
        cluster.Children.Add(Text(T("Edit.PinNote"), subtle: true, wrap: true));
        return cluster;
    }

    private UIElement StepBar()
    {
        Button Step(string label, FrameworkElement target)
        {
            var b = new Button { Content = label };
            b.Click += (_, _) => target.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0, AnimationDesired = true });
            return b;
        }
        return Row(Step(T("Edit.Step1"), _places), Text("›", subtle: true), Step(T("Edit.Step2"), _info), Text("›", subtle: true), Step(T("Edit.Step3"), _appearance));
    }

    // Narrow window (< ~1000 px): preview at the top of the left column, above step 1.
    private void ApplyWidth(double width)
    {
        bool narrow = width < NarrowWidth;
        if (narrow == _narrow) return;
        _narrow = narrow;
        if (narrow)
        {
            _rightColumn.Child = null;
            _previewSlotTop.Children.Add(_preview);
            _rightColumn.Visibility = Visibility.Collapsed;
        }
        else
        {
            _previewSlotTop.Children.Clear();
            _rightColumn.Child = _preview;
            _rightColumn.Visibility = Visibility.Visible;
        }
    }

    // ---- Config ----

    private void LoadConfig()
    {
        var (config, error) = ConfigFile.Read();
        if (config is null)
        {
            if (error is not null) _loadError = T("Edit.ConfigBroken", error.In(L.Language));
            AppLog.Write(error is null ? "no config.json yet, starting empty" : $"config error: {SafeLog.WithoutQuoted(error.ToString())}");
            return;
        }
        _state.Globals = config;
        foreach (var p in config.Places) _state.Places.Add(new PlaceItem(p));
        AppLog.Write($"config loaded: {config.Places.Count} places");
    }

    // The Settings page may have just written: read that part again before estimating and before saving.
    private void ReloadGlobals()
    {
        if (ConfigFile.Read().Config is { } config) _state.Globals = config;
    }

    private void Save()
    {
        var bad = _state.Places.FirstOrDefault(p => string.IsNullOrWhiteSpace(p.Config.DisplayName));
        if (bad is not null)
        {
            _saveStatus.Text = T("Edit.NameEmpty");
            return;
        }
        try
        {
            ReloadGlobals();
            var config = _state.CurrentConfig();
            config.SaveTo(ConfigFile.Path);
            AppLog.Write($"config.json saved: {config.Places.Count} places [{string.Join(" | ", config.Places.Select((p, i) => $"slot{i} {p.Unit?.ToString() ?? "app"}/{p.Language?.ToString() ?? "app"} [{string.Join(",", p.Metrics)}] look={p.EffectiveAppearance.Describe()}"))}]");
            _saveButton.IsEnabled = false;
            _saveStatus.Text = T("Edit.Saved", DateTime.Now.ToString("HH:mm:ss"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _saveStatus.Text = T("Edit.SaveFailed", ex.Message);
        }
        RefreshSystem();
    }

    private void MarkDirty()
    {
        _saveButton.IsEnabled = true;
        _saveStatus.Text = T("Edit.Unsaved");
    }

    // ---- Status ----

    // Reads the system (WidgetManager COM + assignments.json + app-calls.json): only when loading the page, adding/deleting/reordering,
    // saving, or pressing "Refresh status" - NOT on every change of a knob.
    internal void RefreshSystem()
    {
        ReloadGlobals();
        try
        {
            _pinned = Microsoft.Windows.Widgets.Providers.WidgetManager.GetDefault().GetWidgetInfos()?.Length ?? 0;
        }
        catch (Exception ex)
        {
            _pinned = null;
            AppLog.Write($"WidgetManager failed: {ex}");
        }
        _map = File.Exists(AssignmentsPath) ? WidgetAssignments.FromJson(SafeRead(AssignmentsPath)) : new WidgetAssignments();
        _appCallsToday = new DailyCallCounter(AppCallsPath, TimeProvider.System).Today();
        RefreshStatus();
    }

    private int? _pinned;
    private WidgetAssignments _map = new();
    private double _appCallsToday;

    // Redraws the status line from the values already read + quota estimate (pure and cheap calculation) - on every edit.
    private void RefreshStatus()
    {
        var q = QuotaEstimate.For(_state.CurrentConfig());
        double appCalls = _appCallsToday;
        bool appAbove = appCalls > AppQuota.SoftBudgetPerDay;
        _summary.Text = EditStatus.Summary(L.Language, _state.Places.Count, _pinned, q.CallsPerDay, appCalls);
        SetWarn(_summary, q.AboveSafeBudget || appAbove);
        var info = ProviderCatalog.Get(_state.Globals.Provider);
        bool openMeteo = info.Id == ProviderCatalog.OpenMeteo;
        _quotaDetail.Text = (openMeteo
                ? T("Edit.QuotaOpen", QuotaEstimate.SafeBudgetPerDay, AppQuota.SoftBudgetPerDay, OpenMeteoDailyLimit)
                : T("Edit.QuotaKeyed", info.Name, q.CallsPerRequest.ToString("0.#", L.Language.Info().Culture), info.FreeLimits(L.Language))) +
            (q.AboveSafeBudget ? " " + T("Edit.QuotaOver") : "");

        var bySlot = _map.Slots.ToDictionary(kv => kv.Value, kv => kv.Key);
        _assignments.Text = _state.Places.Count == 0
            ? ""
            : T("Edit.Slots") + "\n" + string.Join("\n", _state.Places.Select((p, i) => "  " + T("Edit.Slot", i + 1, p.Config.DisplayName,
                bySlot.TryGetValue(i, out var id) ? $"{T("Edit.SlotUsed")} (…{id[^Math.Min(8, id.Length)..]})" : T("Edit.SlotFree")))) +
              (_map.Slots.Any(kv => kv.Value >= _state.Places.Count) ? "\n  " + T("Edit.SlotExtra") : "");
        _places.RefreshAddButton();
    }

    private static string SafeRead(string path)
    {
        try { return File.ReadAllText(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return ""; }
    }
}
