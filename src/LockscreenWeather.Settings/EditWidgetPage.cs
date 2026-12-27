using System.Collections.ObjectModel;
using LockscreenWeather.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static LockscreenWeather.Settings.L;
using static LockscreenWeather.Settings.UiKit;

namespace LockscreenWeather.Settings;

/// <summary>1 dia diem trong danh sach.</summary>
internal sealed record PlaceItem(PlaceConfig Config)
{
    public override string ToString() =>
        $"{Config.DisplayName}   ({Config.Latitude:0.###}, {Config.Longitude:0.###}{(Config.TimeZone is null ? "" : " · " + Config.TimeZone)})";
}

/// <summary>
/// Trang thai dung chung cua man hinh CHINH SUA WIDGET: danh sach dia diem (thu tu = o widget) + dia diem dang chon.
/// Buoc 2 va 3 ap cho dia diem dang chon o buoc 1. Moi thay doi -> Changed (xem truoc + "chua luu").
/// </summary>
internal sealed class EditorState
{
    public ObservableCollection<PlaceItem> Places { get; } = new();
    // Moi thu ngoai danh sach dia diem do trang Cai dat quan ly; giu o day de Luu khong ghi de.
    public AppConfig Globals { get; set; } = AppConfig.Empty;

    // Lua chon theo ID dia diem (khong theo chi so): keo tha trong ListView = Remove + Insert, chi so trung gian
    // khong con dung; ID thi van chi dung dia diem sau khi chen lai.
    private string? _selectedId;

    /// <summary>Dang thay 1 phan tu (Update): ListView tam bo chon (-1) - khong coi la doi lua chon.</summary>
    public bool IsReplacing { get; private set; }

    /// <summary>Doi dia diem dang chon (buoc 2, 3, xem truoc ve lai).</summary>
    public event Action? SelectionChanged;

    /// <summary>Noi dung dia diem doi (them/xoa/doi thu tu/sua).</summary>
    public event Action? Changed;

    /// <summary>Danh sach doi cau truc (them/xoa/doi thu tu) - KHONG gom sua 1 dia diem.</summary>
    public event Action? ListChanged;

    public EditorState() => Places.CollectionChanged += (_, _) =>
    {
        if (IsReplacing) return;
        ListChanged?.Invoke();
        Changed?.Invoke();
    };

    /// <summary>Chi so cua dia diem dang chon; -1 neu chua chon hoac dia diem tam vang (giua Remove va Insert khi keo tha).</summary>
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
    /// Thay cau hinh 1 dia diem (giu lua chon). Bao Changed 1 lan. Cau hinh khong doi -> bo qua: control WinUI
    /// (RadioButtons/ComboBox) co the phat SelectionChanged tre luc nap, khong duoc coi la "co thay doi chua luu".
    /// </summary>
    public void Update(int index, PlaceConfig config)
    {
        if (index < 0 || index >= Places.Count || Same(Places[index].Config, config)) return;
        IsReplacing = true;
        try { Places[index] = new PlaceItem(config); }
        finally { IsReplacing = false; }
        Changed?.Invoke();
    }

    // Record so sanh Metrics theo tham chieu: so them noi dung danh sach. Ngoai hinh null va Default (vd. config
    // sua tay co "appearance": {}) la mot - deu ghi ra file nhu nhau (Serialize bo appearance khi la mac dinh).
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
/// Man hinh CHINH SUA WIDGET: trang thai gon, thanh buoc, cot trai 3 buoc (cuon),
/// cot phai xem truoc (co dinh; cua so hep -> len dau cot trai), thanh Luu. Luu tuong minh:
/// 1 lan ghi config.json, provider nap lai qua watcher.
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

    /// <param name="previous">Trang cu (doi ngon ngu): giu thay doi chua luu.</param>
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

        // ---- Dau trang: trang thai gon + thanh buoc ----
        var top = new StackPanel { Spacing = 6, Padding = new Thickness(24, 16, 24, 8) };
        top.Children.Add(Header(T("Edit.Title"), 24));
        top.Children.Add(_summary);
        top.Children.Add(_quotaDetail);
        top.Children.Add(refresh);
        top.Children.Add(StepBar());

        // ---- Cot trai: 3 buoc ----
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

        // ---- Thanh Luu ----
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

        // Nguong hep tinh theo cua so, khong theo trang (tru pane NavigationView).
        SizeChanged += (_, e) => ApplyWidth(XamlRoot?.Size.Width ?? e.NewSize.Width);

        RefreshSystem();
        if (_state.Places.Count > 0) _state.SelectedIndex = Math.Max(0, previous is { IsDirty: true } ? previous._state.SelectedIndex : 0);
        ShowAppearance();
        _saveButton.IsEnabled = false;
        _saveStatus.Text = _loadError ?? "";
        if (previous is { IsDirty: true }) MarkDirty();
    }

    // null khi trung mac dinh: file cua nguoi khong chinh ngoai hinh giu y nguyen (khong ghi "appearance").
    private static CardAppearance? Normalize(CardAppearance look) => look == CardAppearance.Default ? null : look;

    private void ShowAppearance() =>
        _appearance.Show(_state.Selected?.DisplayName, _state.Selected?.EffectiveAppearance);

    // Cum gan/ghim widget (hau du an, 0.4.3.0): bang "widget theo o" + nut mo Settings → Lock screen (chuyen tu dau
    // trang xuong day) + dong "app khong tu ghim/go". Nut luon hien, ke ca khi chua co dia diem.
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

    // Cua so hep (< ~1000 px): xem truoc len dau cot trai, tren buoc 1.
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

    // ---- Cau hinh ----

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

    // Trang Cai dat co the vua ghi: doc lai phan do truoc khi uoc tinh va truoc khi Luu.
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

    // ---- Trang thai ----

    // Doc he thong (WidgetManager COM + assignments.json + app-calls.json): chi khi nap trang, them/xoa/doi thu tu,
    // luu, hoac bam "Lam moi trang thai" - KHONG moi lan bam num.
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

    // Ve lai dong trang thai tu gia tri da doc + uoc tinh quota (tinh thuan, re) - moi lan chinh.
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
