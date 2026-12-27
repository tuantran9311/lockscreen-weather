namespace LockscreenWeather.Core.Tests;

// fetches by itself when the detail cache is older than 15 minutes; Refresh is locked for 60 seconds against double clicks
// (per place); an open app refreshes the viewed place by itself every 30 minutes.
public class DetailFetchPolicyTests
{
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-12-25T10:00:00+09:00");

    [Fact]
    public void Constants_match_the_plan()
    {
        Assert.Equal(TimeSpan.FromMinutes(15), DetailFetchPolicy.MaxDetailAge);
        Assert.Equal(TimeSpan.FromSeconds(60), DetailFetchPolicy.ManualRefreshLock);
        Assert.Equal(TimeSpan.FromMinutes(30), DetailFetchPolicy.AutoRefreshWhileOpen);
    }

    [Fact]
    public void No_detail_cache_fetches()
    {
        var policy = new DetailFetchPolicy(new FixedTimeProvider(T0));
        Assert.True(policy.ShouldAutoFetch(null));
    }

    [Theory]
    [InlineData(14 * 60 + 59, false)]
    [InlineData(15 * 60, false)]
    [InlineData(15 * 60 + 1, true)]
    [InlineData(-600, false)] // PC clock set back: data "from the future" is not fetched over and over
    public void Fetches_only_when_detail_cache_is_older_than_15_minutes(int ageSeconds, bool expected)
    {
        var policy = new DetailFetchPolicy(new FixedTimeProvider(T0));
        Assert.Equal(expected, policy.ShouldAutoFetch(T0.AddSeconds(-ageSeconds)));
    }

    [Theory]
    [InlineData(59, false)]
    [InlineData(60, true)]
    public void Manual_refresh_is_locked_for_60_seconds(int afterSeconds, bool expected)
    {
        var time = new FixedTimeProvider(T0);
        var policy = new DetailFetchPolicy(time);

        Assert.True(policy.TryBeginManualRefresh("bangkok"));
        time.Now = T0.AddSeconds(afterSeconds);
        Assert.Equal(expected, policy.TryBeginManualRefresh("bangkok"));
    }

    [Fact]
    public void Lock_is_per_place()
    {
        var policy = new DetailFetchPolicy(new FixedTimeProvider(T0));

        Assert.True(policy.TryBeginManualRefresh("bangkok"));
        Assert.True(policy.TryBeginManualRefresh("tokyo"));
        Assert.False(policy.TryBeginManualRefresh("bangkok"));
    }

    [Fact]
    public void A_refused_press_does_not_extend_the_lock()
    {
        var time = new FixedTimeProvider(T0);
        var policy = new DetailFetchPolicy(time);

        policy.TryBeginManualRefresh("bangkok");
        time.Now = T0.AddSeconds(30);
        Assert.False(policy.TryBeginManualRefresh("bangkok"));
        time.Now = T0.AddSeconds(60);
        Assert.True(policy.TryBeginManualRefresh("bangkok"));
    }
}
