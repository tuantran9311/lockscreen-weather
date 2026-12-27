namespace LockscreenWeather.Core;

/// <summary>
/// Timing of the app's detail data: fetches by itself when the detail cache is older than 15 minutes;
/// the Refresh button is locked for 60 seconds against double clicks (per place); an open app refreshes by itself every 30 minutes.
/// </summary>
public sealed class DetailFetchPolicy(TimeProvider time)
{
    public static TimeSpan MaxDetailAge { get; } = TimeSpan.FromMinutes(15);
    public static TimeSpan ManualRefreshLock { get; } = TimeSpan.FromSeconds(60);
    public static TimeSpan AutoRefreshWhileOpen { get; } = TimeSpan.FromMinutes(30);

    private readonly Dictionary<string, DateTimeOffset> _lastManual = new();

    /// <summary>No detail cache yet, or (strictly) older than 15 minutes -> fetch.</summary>
    public bool ShouldAutoFetch(DateTimeOffset? detailFetchedAt) =>
        detailFetchedAt is not { } t || time.GetUtcNow() - t > MaxDetailAge;

    /// <summary>true = refresh allowed (records the lock time); false = still within 60 seconds of the last accepted one.</summary>
    public bool TryBeginManualRefresh(string placeId)
    {
        var now = time.GetUtcNow();
        if (_lastManual.TryGetValue(placeId, out var last) && now - last < ManualRefreshLock) return false;
        _lastManual[placeId] = now;
        return true;
    }
}
