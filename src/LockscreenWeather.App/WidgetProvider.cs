using System.Runtime.InteropServices;
using LockscreenWeather.Core;
using Microsoft.Windows.Widgets.Providers;

namespace LockscreenWeather.App;

// The CLSID must match AppxManifest.xml (com:Class Id and CreateInstance ClassId).
[ComVisible(true)]
[ClassInterface(ClassInterfaceType.None)]
[Guid("FCFF6F21-A0DE-4885-AC76-7AD38341775D")]
internal sealed class WidgetProvider : IWidgetProvider
{
    // Every 5 minutes: check whether a fetch is due (>= 1 interval since the last one) and push the card again if its content changed
    // (e.g. the "Stale" label when the data is older than 2 intervals). Real data is fetched only after a full interval -> saves quota.
    private static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(5);

    public static readonly ManualResetEvent NoWidgetsLeft = new(false);

    private static readonly object Gate = new();
    private static readonly Dictionary<string, string?> Widgets = new(); // id -> JSON pushed last
    private static readonly SemaphoreSlim TickLock = new(1, 1);
    private static readonly Lazy<Engine> Shared = new(Engine.Create);
    private static Timer? _timer;

    // instance -> slot (place index) in the order the instances were created, stored in LocalState/assignments.json (the management app reads it).
    private static readonly string AssignmentsPath = Path.Combine(Log.Folder, "assignments.json");
    private static readonly WidgetAssignments Assignments = LoadAssignments();

    // the management app saves config.json -> the provider (if running) reloads it and pushes again at once.
    private static FileSystemWatcher? _configWatcher;
    private static Timer? _configDebounce;
    private static volatile bool _reloadRequested;

    public WidgetProvider()
    {
        Log.Write("WidgetProvider ctor");
        RecoverRunningWidgets();
        lock (Gate)
        {
            _timer ??= new Timer(_ => _ = TickAsync("timer"), null, TickInterval, TickInterval);
            _configWatcher ??= WatchConfig();
        }
    }

    // ---- Assign instance -> place ----

    private static WidgetAssignments LoadAssignments()
    {
        try
        {
            var a = File.Exists(AssignmentsPath) ? WidgetAssignments.FromJson(File.ReadAllText(AssignmentsPath)) : new WidgetAssignments();
            Log.Write($"assignments: {Describe(a)}");
            return a;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write($"could not read assignments: {ex.Message}");
            return new WidgetAssignments();
        }
    }

    private static string Describe(WidgetAssignments a) =>
        a.Count == 0 ? "(empty)" : string.Join(", ", a.Slots.Select(kv => $"slot{kv.Value}={kv.Key}"));

    // Call while holding Gate.
    private static void SaveAssignments(string why)
    {
        try
        {
            string tmp = AssignmentsPath + ".tmp";
            File.WriteAllText(tmp, Assignments.ToJson());
            File.Move(tmp, AssignmentsPath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write($"could not write assignments: {ex.Message}");
        }
        Log.Write($"assigned ({why}): {Describe(Assignments)}");
    }

    // Recover the pinned widgets (if the host stopped and restarted the provider) and sync the assignment map in the order reported by the host.
    private static void RecoverRunningWidgets()
    {
        try
        {
            var infos = WidgetManager.GetDefault().GetWidgetInfos();
            if (infos is null) return;
            var ids = new List<string>();
            foreach (var info in infos)
            {
                ids.Add(info.WidgetContext.Id);
                lock (Gate) Widgets.TryAdd(info.WidgetContext.Id, null);
                Log.Write($"recover id={info.WidgetContext.Id} size={info.WidgetContext.Size} active={info.WidgetContext.IsActive}");
            }
            lock (Gate)
                if (Assignments.Reconcile(ids)) SaveAssignments("recover");
            if (infos.Length > 0) _ = TickAsync("recover");
        }
        catch (Exception ex)
        {
            Log.Write($"recover failed: {ex.GetType().Name} 0x{ex.HResult:X8} {ex.Message}");
        }
    }

    // ---- Watch config.json ----

    private static FileSystemWatcher? WatchConfig()
    {
        try
        {
            var w = new FileSystemWatcher(Log.Folder)
            {
                Filters = { "config.json", ProviderKeyStore.FileName },
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
            };
            FileSystemEventHandler changed = (_, e) => ConfigTouched($"{e.Name} {e.ChangeType}");
            w.Changed += changed;
            w.Created += changed;
            w.Renamed += (_, e) => ConfigTouched($"{e.Name} Renamed");
            w.EnableRaisingEvents = true;
            return w;
        }
        catch (Exception ex)
        {
            Log.Write($"cannot watch config.json: {ex.GetType().Name} {ex.Message}");
            return null;
        }
    }

    // Writing a file raises several events in a row: collect them, reload only 500 ms after the last one.
    private static void ConfigTouched(string kind)
    {
        Log.Write($"config changed ({kind})");
        lock (Gate)
        {
            _configDebounce ??= new Timer(_ =>
            {
                _reloadRequested = true;
                lock (Gate) foreach (var id in Widgets.Keys.ToArray()) Widgets[id] = null;
                _ = TickAsync("config-changed");
            });
            _configDebounce.Change(TimeSpan.FromMilliseconds(500), Timeout.InfiniteTimeSpan);
        }
    }

    public void CreateWidget(WidgetContext widgetContext)
    {
        lock (Gate)
        {
            Widgets[widgetContext.Id] = null;
            int? slot = Assignments.Assign(widgetContext.Id);
            SaveAssignments($"create {widgetContext.Id} -> {(slot is null ? "no free slot" : "slot" + slot)}");
        }
        NoWidgetsLeft.Reset(); // last widget removed and quickly added again: do not let Main exit
        Log.Write($"CreateWidget id={widgetContext.Id} def={widgetContext.DefinitionId} size={widgetContext.Size}");
        _ = TickAsync("create");
    }

    public void DeleteWidget(string widgetId, string customState)
    {
        bool empty;
        lock (Gate)
        {
            Widgets.Remove(widgetId);
            empty = Widgets.Count == 0;
            if (Assignments.Release(widgetId)) SaveAssignments($"delete {widgetId}");
        }
        Log.Write($"DeleteWidget id={widgetId}");
        if (empty) NoWidgetsLeft.Set();
    }

    public void OnActionInvoked(WidgetActionInvokedArgs actionInvokedArgs) =>
        Log.Write($"OnActionInvoked id={actionInvokedArgs.WidgetContext.Id} verb={actionInvokedArgs.Verb}");

    public void OnWidgetContextChanged(WidgetContextChangedArgs contextChangedArgs)
    {
        var ctx = contextChangedArgs.WidgetContext;
        Log.Write($"OnWidgetContextChanged id={ctx.Id} size={ctx.Size}");
        ForgetPushed(ctx.Id);
        _ = TickAsync("context");
    }

    public void Activate(WidgetContext widgetContext)
    {
        Log.Write($"Activate id={widgetContext.Id}");
        lock (Gate)
        {
            Widgets.TryAdd(widgetContext.Id, null);
            if (Assignments.SlotOf(widgetContext.Id) is null && Assignments.Assign(widgetContext.Id) is not null)
                SaveAssignments($"activate {widgetContext.Id}");
        }
        NoWidgetsLeft.Reset();
        ForgetPushed(widgetContext.Id);
        _ = TickAsync("activate");
    }

    public void Deactivate(string widgetId) => Log.Write($"Deactivate id={widgetId}");

    private static void ForgetPushed(string id)
    {
        lock (Gate)
            if (Widgets.ContainsKey(id)) Widgets[id] = null;
    }

    /// <summary>
    /// Push the current card at once (never leave it empty), fetch if due, then push again.
    /// Whole ticks run one after another under TickLock: Engine may be used by 1 thread only, and an old card
    /// cannot be pushed over a card that was just refreshed.
    /// </summary>
    private static async Task TickAsync(string reason)
    {
        try
        {
            await TickLock.WaitAsync();
            try
            {
                var engine = Shared.Value;
                if (_reloadRequested)
                {
                    _reloadRequested = false;
                    engine.Reload();
                }
                PushAll(engine, reason + "/current");
                if (!engine.IsRefreshDue()) return;
                await engine.RefreshAsync(reason);
                PushAll(engine, reason + "/refreshed");
            }
            finally
            {
                TickLock.Release();
            }
        }
        catch (Exception ex)
        {
            Log.Write($"tick failed reason={reason}: {ex}");
        }
    }

    // Each instance gets the card of the place in its assigned slot; pushed only when the content changes.
    private static void PushAll(Engine engine, string reason)
    {
        (string Id, string Json)[] pending;
        lock (Gate)
            pending = Widgets
                .Select(kv => (kv.Key, Json: engine.CardFor(Assignments.SlotOf(kv.Key)), Last: kv.Value))
                .Where(x => x.Json != x.Last)
                .Select(x => (x.Key, x.Json))
                .ToArray();
        foreach (var (id, json) in pending)
        {
            try
            {
                WidgetManager.GetDefault().UpdateWidget(new WidgetUpdateRequestOptions(id) { Template = json, Data = "{}" });
                int? slot;
                lock (Gate)
                {
                    if (Widgets.ContainsKey(id)) Widgets[id] = json;
                    slot = Assignments.SlotOf(id);
                }
                Log.Write($"UpdateWidget id={id} slot={(slot?.ToString() ?? "-")} reason={reason}");
            }
            catch (Exception ex)
            {
                Log.Write($"UpdateWidget failed id={id} reason={reason}: {ex.GetType().Name} 0x{ex.HResult:X8} {ex.Message}");
            }
        }
    }
}

/// <summary>
/// Connects config + WeatherService + cache + card.
/// Use only under TickLock. Every real request is written to refresh-log.txt (to count quota).
/// </summary>
internal sealed class Engine
{
    private static readonly string ConfigPath = Path.Combine(Log.Folder, "config.json");

    private readonly JsonFileWeatherCache _cache = new(Path.Combine(Log.Folder, "cache"));
    private readonly ProviderFactory _factory = ProviderFactory.Create(h => new LoggingHandler(h), Log.Folder, TimeProvider.System, Log.AppVersion);
    private WeatherService _service;
    private (string Provider, string? Key) _source = (ProviderCatalog.OpenMeteo, null);
    private readonly Dictionary<string, PlaceWeatherResult> _results = new();
    private AppConfig? _config;
    // Language + units of Windows, for settings the user has not chosen.
    private DisplaySettings _system = DisplaySettings.FromWindows();
    private bool _newPlacePending;

    // The interval counts from the last ATTEMPT (success or failure): during a long offline period there is still only 1 attempt per interval
    // (+1 retry inside WeatherService) -> within budget. Provider just started: count from the oldest cache time.
    private DateTimeOffset? _lastAttempt;

    private Engine()
    {
        _service = _factory.Service(_source.Provider, _source.Key, _cache);
    }

    public static Engine Create()
    {
        var engine = new Engine();
        engine.Reload();
        return engine;
    }

    /// <summary>Reloads config.json. New place without cache -> fetch at once.</summary>
    public void Reload()
    {
        _system = DisplaySettings.FromWindows();
        try
        {
            if (!File.Exists(ConfigPath))
            {
                File.Copy(Path.Combine(AppContext.BaseDirectory, "config.default.json"), ConfigPath);
                Log.Write($"default config created: {ConfigPath}");
            }
            var (config, error) = AppConfig.TryParse(File.ReadAllText(ConfigPath));
            if (config is null)
            {
                // Broken config: keep the running config (if any) so that the card is not empty.
                Log.Write($"config error: {SafeLog.WithoutQuoted(error?.ToString())}" + (_config is null ? "" : " -> keeping the previous config"));
                return;
            }
            _config = config;
            foreach (var stale in _results.Keys.Where(id => config.Places.All(p => p.Id != id)).ToList()) _results.Remove(stale);
            var source = (config.Provider, _factory.SavedKey(config.Provider));
            bool sourceChanged = source != _source;
            if (sourceChanged)
            {
                _source = source;
                _service = _factory.Service(source.Provider, source.Item2, _cache);
            }
            // New place, source changed, or the cache belongs to another source -> fetch at once.
            _newPlacePending = (sourceChanged && _lastAttempt is not null)
                || config.Places.Any(p => _cache.TryLoad(p.Id) is not { } c || !ProviderCatalog.Matches(config.Provider, c.Provider));
            Log.Write($"config: {config.Places.Count} places, interval={config.RefreshInterval.TotalMinutes} min, language={config.Language?.ToString() ?? "auto"}, source={config.Provider}{(ProviderCatalog.Get(config.Provider).NeedsKey && _source.Key is null ? " (no key yet)" : "")}" +
                string.Concat(config.Places.Select((p, i) =>
                    $" | slot{i} {p.Unit?.ToString() ?? "app"}/{p.Language?.ToString() ?? "app"} [{string.Join(",", p.Metrics)}]" +
                    $" look={p.EffectiveAppearance.Describe()}")) +
                (_newPlacePending ? " | fetching now" : ""));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Write($"could not read config {ConfigPath}: {ex.Message}");
        }
    }

    public bool IsRefreshDue()
    {
        if (_config is not { Places.Count: > 0 }) return false;
        _cache.DeleteExpired(_config.Places.Select(p => p.Id), DateTimeOffset.UtcNow);
        if (_newPlacePending) return true;
        DateTimeOffset? last = _lastAttempt;
        if (last is null)
        {
            var stamps = _config.Places.Select(p => _cache.TryLoad(p.Id)?.FetchedAt).ToList();
            last = stamps.Any(s => s is null) ? null : stamps.Min();
        }
        return RefreshPolicy.IsDue(last, DateTimeOffset.UtcNow, RefreshPolicy.IntervalFor(_config));
    }

    public async Task RefreshAsync(string reason)
    {
        if (_config is not { Places.Count: > 0 } config) return;
        _lastAttempt = DateTimeOffset.UtcNow;
        _newPlacePending = false;
        var results = await _service.RefreshAsync(config.Places.Select(p => p.ToPlace()).ToList(), config.AllMetrics);
        foreach (var r in results) _results[r.PlaceId] = r;
        var first = results[0];
        string dataAt = first.FetchedAt?.ToLocalTime().ToString("HH:mm") ?? "-";
        Log.Write($"refresh reason={reason} places={results.Count} source={first.Provider ?? "-"} result={first.Freshness} failure={first.Failure} data-at={dataAt} error={first.Error ?? "-"}");
    }

    /// <summary>Card JSON for 1 slot. Never empty: not configured / slot without a place still gets a guide card.</summary>
    public string CardFor(int? slot)
    {
        var now = DateTimeOffset.UtcNow;
        if (_config is null)
        {
            // Config broken from the start: still do not leave the card empty.
            var noData = new PlaceWeatherResult("", Freshness.NoData, null, null, null);
            var settings = new CardSettings("", TemperatureUnit.Celsius, _system.Language, AppConfig.DefaultMetrics);
            return WidgetCard.ToAdaptiveCardJson(CardFormatter.Format(noData, settings, now, TimeSpan.FromMinutes(30)), language: _system.Language);
        }
        if (slot is not { } s || s >= _config.Places.Count)
        {
            var language = _config.DisplayFor(_config.Places.FirstOrDefault(), _system).Language;
            return WidgetCard.ToAdaptiveCardJson(CardFormatter.NoPlaceForSlot(language), language: language);
        }
        var place = _config.Places[s];
        var result = _results.TryGetValue(place.Id, out var r) ? r : PlaceWeatherResult.FromStoredCache(place.Id, _cache);
        var card = _config.CardSettingsFor(place, _system);
        // appearance per place (default = the old card). Guide cards (empty slot, not configured) have no knobs.
        return WidgetCard.ToAdaptiveCardJson(CardFormatter.Format(result, card, now, _config.RefreshInterval), place.Appearance, card.Language);
    }

    private sealed class LoggingHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            try
            {
                var response = await base.SendAsync(request, cancellationToken);
                Log.Write($"request HTTP {(int)response.StatusCode} {SafeLog.Target(request.RequestUri)}");
                return response;
            }
            catch (Exception ex)
            {
                Log.Write($"request ERROR {ex.GetType().Name} {SafeLog.Target(request.RequestUri)}");
                throw;
            }
        }
    }
}
