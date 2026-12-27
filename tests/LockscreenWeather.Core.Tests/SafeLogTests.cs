namespace LockscreenWeather.Core.Tests;

public class SafeLogTests
{
    [Fact]
    public void Target_is_the_host_only()
    {
        string s = SafeLog.Target(new Uri("https://user:pw@api.example.com/forecast/SECRET/13.754,100.5014?key=SECRET&lat=13.754"));
        Assert.Equal("api.example.com", s);
        Assert.Equal("-", SafeLog.Target(null));
        Assert.Equal("-", SafeLog.Target(new Uri("/a?key=SECRET", UriKind.Relative)));
    }

    [Fact]
    public void Config_errors_lose_the_place_id()
    {
        var (_, error) = AppConfig.TryParse("""{"schemaVersion":2,"places":[{"id":"my-home","displayName":"Home","latitude":999,"longitude":1}]}""");
        Assert.Contains("my-home", error!.ToString());
        Assert.DoesNotContain("my-home", SafeLog.WithoutQuoted(error!.ToString()));
    }

    [Fact]
    public void User_folder_is_replaced() =>
        Assert.Equal(@"khong doc duoc ~\AppData\x.json", SafeLog.WithoutUserFolder(@"khong doc duoc d:\home\SomeOne\AppData\x.json", @"D:\Home\someone"));
}

public class DefaultConfigTests
{
    // The real file shipped in the package: the first run has no places.
    [Fact]
    public void Shipped_default_config_has_no_places()
    {
        var (config, error) = AppConfig.TryParse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "config.default.json")));
        Assert.Null(error);
        Assert.Empty(config!.Places);
        Assert.Equal(TimeSpan.FromMinutes(30), config.RefreshInterval);
    }

    [Fact]
    public void Empty_config_shows_the_guide_card_not_a_blank_one()
    {
        var card = CardFormatter.NoPlaceForSlot(UiLanguage.Vietnamese);
        Assert.False(string.IsNullOrWhiteSpace(card.FreshnessText));
        Assert.Equal(CardState.NoData, card.State);
    }
}
