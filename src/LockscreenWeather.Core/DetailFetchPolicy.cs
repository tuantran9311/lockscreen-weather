namespace LockscreenWeather.Core;

/// <summary>
/// Nhip lay du lieu chi tiet cua app: tu lay khi cache chi tiet cu hon 15 phut;
/// nut Lam moi khoa 60 giay chong bam dup (theo tung dia diem); app dang mo tu lam moi moi 30 phut.
/// </summary>
public sealed class DetailFetchPolicy(TimeProvider time)
{
    public static TimeSpan MaxDetailAge { get; } = TimeSpan.FromMinutes(15);
    public static TimeSpan ManualRefreshLock { get; } = TimeSpan.FromSeconds(60);
    public static TimeSpan AutoRefreshWhileOpen { get; } = TimeSpan.FromMinutes(30);

    private readonly Dictionary<string, DateTimeOffset> _lastManual = new();

    /// <summary>Chua co cache chi tiet, hoac cu hon (strictly) 15 phut -> lay.</summary>
    public bool ShouldAutoFetch(DateTimeOffset? detailFetchedAt) =>
        detailFetchedAt is not { } t || time.GetUtcNow() - t > MaxDetailAge;

    /// <summary>true = duoc lam moi (ghi moc khoa); false = con trong 60 giay tu lan duoc chap nhan truoc.</summary>
    public bool TryBeginManualRefresh(string placeId)
    {
        var now = time.GetUtcNow();
        if (_lastManual.TryGetValue(placeId, out var last) && now - last < ManualRefreshLock) return false;
        _lastManual[placeId] = now;
        return true;
    }
}
