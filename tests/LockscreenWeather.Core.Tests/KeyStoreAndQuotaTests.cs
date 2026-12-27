using System.Runtime.Versioning;
using System.Text;

namespace LockscreenWeather.Core.Tests;

[SupportedOSPlatform("windows")]
public class ProviderKeyStoreTests
{
    private const string Key = KeyedProviderTests.Key;

    [Fact]
    public void Keys_round_trip_encrypted_and_can_be_deleted()
    {
        using var dir = new TempDir();
        string path = Path.Combine(dir.Path, ProviderKeyStore.FileName);
        var store = new ProviderKeyStore(path);
        Assert.Null(store.Get("a"));
        store.Set("a", $"  {Key}\n");
        store.Set("b", "other");
        Assert.Equal((Key, "other"), (new ProviderKeyStore(path).Get("a"), store.Get("b")));
        AssertNoKey(dir.Path);
        store.Set("a", null);
        Assert.Null(store.Get("a"));
        Assert.Equal("other", store.Get("b"));
    }

    [Fact]
    public void Damaged_file_means_no_key()
    {
        using var dir = new TempDir();
        string path = Path.Combine(dir.Path, ProviderKeyStore.FileName);
        File.WriteAllText(path, "copied from another machine");
        var store = new ProviderKeyStore(path);
        Assert.Null(store.Get("a"));
        store.Set("a", Key);
        Assert.Equal(Key, store.Get("a"));
    }

    [Theory, InlineData(""), InlineData("a b"), InlineData("a\r\nX-Header: 1"), InlineData("khóa")]
    public void Malformed_keys_are_refused(string key) => Assert.Null(ProviderKeyStore.Normalize(key));

    public static TheoryData<string, int> EveryOutcome
    {
        get
        {
            var data = new TheoryData<string, int>();
            foreach (var p in ProviderCatalog.Selectable.Where(p => p.NeedsKey))
                foreach (int status in new[] { 200, 0, 401, 429, 500, 299 }) data.Add(p.Id, status); // 299 = 200 with a broken body
            return data;
        }
    }

    // Goes through every branch with the real log of the app, then scans the WHOLE fake LocalState folder: the key must not be anywhere.
    [Theory, MemberData(nameof(EveryOutcome))]
    public async Task The_key_never_reaches_disk_log_or_messages(string id, int status)
    {
        using var dir = new TempDir();
        var time = new FixedTimeProvider(KeyedProviderTests.Now);
        new ProviderKeyStore(Path.Combine(dir.Path, ProviderKeyStore.FileName)).Set(id, Key);
        var lines = new List<string>();
        var server = new RouteHandler(r => status switch
        {
            200 => RouteHandler.Json(KeyedProviderTests.Body(id, r.RequestUri!.AbsolutePath)),
            0 => throw new HttpRequestException("down"),
            299 => RouteHandler.Json(Key + r.RequestUri),
            _ => RouteHandler.Json($$"""{"message":"bad key {{Key}}","url":"{{r.RequestUri}}"}""", status),
        });
        var http = new HttpClient(new DetailCallCountingHandler(new DailyCallCounter(Path.Combine(dir.Path, "app-calls.json"), time), lines.Add, server));
        var factory = new ProviderFactory(http, http, dir.Path, time, null);
        var cache = new JsonFileWeatherCache(Path.Combine(dir.Path, "cache"));
        string? key = factory.SavedKey(id);
        Assert.Equal(Key, key);

        var service = factory.Service(id, key, cache);
        var results = (await service.RefreshAsync([KeyedProviderTests.Tokyo], [])).Append(await service.FetchDetailAsync(KeyedProviderTests.Tokyo, cache)).ToList();
        string? test = (await factory.TestKeyAsync(id, Key, KeyedProviderTests.Tokyo))?.ToString();
        new AppConfig(2, [], TimeSpan.FromMinutes(30), id).SaveTo(Path.Combine(dir.Path, "config.json"));
        File.WriteAllLines(Path.Combine(dir.Path, "log.txt"), [.. lines, .. results.Select(r => r.ToString()), test ?? ""]);

        Assert.NotEmpty(lines);
        Assert.Equal(status == 200, results.All(r => r.Freshness == Freshness.Fresh));
        AssertNoKey(dir.Path);
    }

    private static void AssertNoKey(string folder)
    {
        foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
        {
            byte[] bytes = File.ReadAllBytes(file);
            Assert.True(bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(Key)) < 0 && bytes.AsSpan().IndexOf(Encoding.Unicode.GetBytes(Key)) < 0, file);
        }
    }
}

public class OpenWeatherCapTests
{
    private static CappedCallCounter Counter(TempDir dir, int cap, TimeProvider? time = null) =>
        new(Path.Combine(dir.Path, "calls.txt"), cap, time ?? new FixedTimeProvider(KeyedProviderTests.Now));

    [Fact]
    public void Blocks_at_the_cap_and_resets_the_next_utc_day()
    {
        using var dir = new TempDir();
        var time = new FixedTimeProvider(DateTimeOffset.Parse("2026-12-27T23:59:00Z"));
        var c = Counter(dir, 3, time);
        Assert.Equal([true, true, true, false, false], Enumerable.Range(0, 5).Select(_ => c.TryTake()));
        time.Now = time.Now.AddMinutes(2);
        Assert.True(c.TryTake());
        time.Now = time.Now.AddDays(-1); // setting the clock back does not reopen the quota of an old day
        Assert.Equal([true, true, false], Enumerable.Range(0, 3).Select(_ => c.TryTake()));
    }

    [Fact]
    public void Two_processes_together_never_exceed_the_cap()
    {
        using var dir = new TempDir();
        int taken = 0;
        Parallel.For(0, 4, _ => { var c = Counter(dir, 25); for (int i = 0; i < 10; i++) if (c.TryTake()) Interlocked.Increment(ref taken); });
        Assert.Equal(25, taken);
    }

    [Fact]
    public void Unreadable_count_blocks_the_rest_of_the_day()
    {
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, "calls.txt"), "garbage");
        Assert.False(Counter(dir, 3).TryTake());
        Assert.False(Counter(dir, 3).TryTake());
        Assert.True(Counter(dir, 3, new FixedTimeProvider(KeyedProviderTests.Now.AddDays(1))).TryTake());
    }

    [Fact]
    public async Task At_the_cap_no_request_leaves_the_app()
    {
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, "openweather-calls.txt"), "2026-12-27 899");
        var (factory, http) = KeyedProviderTests.Build(dir, r => RouteHandler.Json(KeyedProviderTests.Body(ProviderCatalog.OpenWeather, r.RequestUri!.AbsolutePath)));
        var r = (await factory.Service(ProviderCatalog.OpenWeather, "k", new JsonFileWeatherCache(dir.Path)).RefreshAsync([KeyedProviderTests.Tokyo, KeyedProviderTests.Tokyo with { Id = "b" }], []))[0];
        Assert.Single(http.Sent); // call 900; call 901 is blocked
        Assert.Equal(RefreshFailure.ApiRejected, r.Failure);
        Assert.Contains("900", r.Error);
    }

    [Fact]
    public async Task Retries_are_counted_too()
    {
        using var dir = new TempDir();
        var (factory, _) = KeyedProviderTests.Build(dir, _ => RouteHandler.Json("", 503));
        await factory.Service(ProviderCatalog.OpenWeather, "k", new JsonFileWeatherCache(dir.Path)).RefreshAsync([KeyedProviderTests.Tokyo], []);
        Assert.Equal("2026-12-27 2", File.ReadAllText(Path.Combine(dir.Path, "openweather-calls.txt")));
    }
}

public class ProviderConfigTests
{
    private static readonly PlaceConfig P = new("tokyo", "Tokyo", 35.6895, 139.6917, "Asia/Tokyo", AppConfig.DefaultMetrics);
    private static AppConfig Config(string provider, int places, int minutes = 30) =>
        new(2, Enumerable.Range(0, places).Select(i => P with { Id = $"p{i}" }).ToList(), TimeSpan.FromMinutes(minutes), provider);

    [Fact]
    public void Provider_round_trips_and_the_default_is_not_written()
    {
        Assert.DoesNotContain("provider", Config(ProviderCatalog.OpenMeteo, 1).Serialize());
        Assert.Equal(ProviderCatalog.Tomorrow, AppConfig.TryParse(Config(ProviderCatalog.Tomorrow, 1).Serialize()).Config!.Provider);
        Assert.Equal(ProviderCatalog.OpenMeteo, AppConfig.TryParse("""{"schemaVersion":2,"places":[]}""").Config!.Provider);
        Assert.Null(AppConfig.TryParse("""{"schemaVersion":2,"places":[],"provider":"met-norway"}""").Config);
    }

    [Theory]
    [InlineData(ProviderCatalog.WeatherApi, 30, 192, false)]
    [InlineData(ProviderCatalog.OpenWeather, 30, 384, false)]
    [InlineData(ProviderCatalog.VisualCrossing, 30, 192, false)]
    [InlineData(ProviderCatalog.Tomorrow, 30, 384, true)]   // 16 calls/hour, limit 25/hour
    [InlineData(ProviderCatalog.Tomorrow, 60, 192, false)]
    [InlineData(ProviderCatalog.PirateWeather, 30, 192, false)]
    public void Four_places_match_the_plan(string id, int minutes, int perDay, bool warn)
    {
        var q = QuotaEstimate.For(Config(id, 4, minutes));
        Assert.Equal((perDay, warn), (q.CallsPerDay, q.AboveSafeBudget));
    }

    [Fact]
    public void Old_cache_files_count_as_open_meteo()
    {
        using var dir = new TempDir();
        var cache = new JsonFileWeatherCache(dir.Path);
        var w = new WeatherSnapshot("Asia/Tokyo", 32400, new(KeyedProviderTests.Now, 1, null, 0, null, null, null, null, null, null), [], []);
        cache.Save("p", w, KeyedProviderTests.Now);
        Assert.Null(cache.TryLoad("p")!.Provider);
        Assert.True(ProviderCatalog.Matches(ProviderCatalog.OpenMeteo, null));
        Assert.True(ProviderCatalog.Matches(ProviderCatalog.OpenMeteo, ProviderCatalog.MetNorway));
        Assert.False(ProviderCatalog.Matches(ProviderCatalog.WeatherApi, null));
        Assert.Contains("Open-Meteo", ProviderCatalog.Get(null).Attribution);
    }

    [Fact]
    public void WeatherApi_data_is_hidden_and_deleted_after_60_minutes()
    {
        using var dir = new TempDir();
        var cache = new JsonFileWeatherCache(dir.Path);
        var at = KeyedProviderTests.Now;
        var w = new WeatherSnapshot("Asia/Tokyo", 32400, new(at, 21, null, 0, null, null, null, null, null, null), [], []);
        cache.Save("p", w, at, ProviderCatalog.WeatherApi);
        var r = new PlaceWeatherResult("p", Freshness.FromCache, w, at, "x", RefreshFailure.Network, ProviderCatalog.WeatherApi);
        CardState State(double minutes) => CardFormatter.Format(r, new CardSettings("T", TemperatureUnit.Celsius, UiLanguage.Vietnamese, []), at.AddMinutes(minutes), TimeSpan.FromMinutes(30)).State;
        Assert.Equal((CardState.Offline, CardState.NoData), (State(60), State(61)));
        Assert.Equal("Chưa có dữ liệu · mất mạng", Screens.Build(r, P, at.AddMinutes(61), TimeSpan.FromMinutes(30)).StatusText);

        cache.DeleteExpired(["p"], at.AddMinutes(60));
        Assert.NotNull(cache.TryLoad("p"));
        cache.DeleteExpired(["p"], at.AddMinutes(61));
        Assert.Empty(Directory.GetFiles(dir.Path));
        Assert.Equal(TimeSpan.FromMinutes(50), RefreshPolicy.IntervalFor(Config(ProviderCatalog.WeatherApi, 1, 60)));
        Assert.Equal(TimeSpan.FromMinutes(60), RefreshPolicy.IntervalFor(Config(ProviderCatalog.OpenMeteo, 1, 60)));
    }

    [Fact]
    public void Release_builds_offer_only_verified_providers()
    {
        Assert.All(ProviderCatalog.Available(includeUnverified: false), p => Assert.True(p.Verified));
        Assert.Equal(6, ProviderCatalog.Available(includeUnverified: true).Count);
        Assert.All(ProviderCatalog.Selectable.Where(p => p.NeedsKey), p => Assert.True(Uri.IsWellFormedUriString(p.KeyUrl, UriKind.Absolute) && p.ApiBase.Length > 0 && p.FreeLimits(UiLanguage.English).Length > 0));
    }

    [Fact]
    public void Shorter_forecasts_change_the_headers()
    {
        Assert.Equal(("3 ngày tới", "Theo giờ — 20 giờ tới"), (WeatherScreenText.DaysHeader(UiLanguage.Vietnamese, 3), WeatherScreenText.HoursHeader(UiLanguage.Vietnamese, 20)));
        Assert.Equal("Theo giờ — 24 giờ tới", WeatherScreenText.HoursHeader(UiLanguage.Vietnamese, 24));
    }
}
