namespace LockscreenWeather.Core.Tests;

// ngoai hinh the theo tung dia diem trong config v2 (truong tuy chon "appearance",
// khong tang schemaVersion). Chi 5 mau / 2 co / dam bat-tat da chung minh tren lock screen; gia tri khac bao loi.
public class AppearanceConfigTests
{
    private const string V1Tokyo = """
    { "places": [ { "id": "tokyo", "displayName": "Tokyo", "latitude": 35.6895, "longitude": 139.6917, "timeZone": "Asia/Tokyo" } ],
      "unit": "Celsius", "language": "Vietnamese", "refreshMinutes": 30 }
    """;

    private static string V2WithAppearance(string appearanceJson) => $$"""
    { "schemaVersion": 2, "places": [
        { "id": "a", "displayName": "A", "latitude": 1, "longitude": 1, "appearance": {{appearanceJson}} } ] }
    """;

    [Fact]
    public void Default_appearance_matches_the_current_card()
    {
        Assert.Equal(new CardAppearance(CardColor.Default, CardTextSize.Default, Bold: true), CardAppearance.Default);
    }

    [Fact]
    public void V1_b2_file_gets_the_default_appearance()
    {
        var (config, error) = AppConfig.TryParse(V1Tokyo);

        Assert.Null(error);
        Assert.Equal(CardAppearance.Default, config!.Places[0].EffectiveAppearance);
    }

    [Fact]
    public void V2_place_without_appearance_gets_the_default()
    {
        var (config, _) = AppConfig.TryParse(GoldenCards.ConfigV2);

        Assert.All(config!.Places, p => Assert.Equal(CardAppearance.Default, p.EffectiveAppearance));
    }

    [Fact]
    public void Appearance_is_read_case_insensitively()
    {
        var (config, error) = AppConfig.TryParse(V2WithAppearance("""{ "Color": "accent", "SIZE": "small", "bold": false }"""));

        Assert.Null(error);
        Assert.Equal(new CardAppearance(CardColor.Accent, CardTextSize.Small, false), config!.Places[0].EffectiveAppearance);
    }

    [Fact]
    public void Missing_knobs_inside_appearance_keep_their_defaults()
    {
        var (config, _) = AppConfig.TryParse(V2WithAppearance("""{ "color": "Good" }"""));

        Assert.Equal(new CardAppearance(CardColor.Good, CardTextSize.Default, true), config!.Places[0].EffectiveAppearance);
    }

    [Theory]
    [InlineData("""{ "color": "Light" }""")]   // P09: khong phan biet duoc -> da loai
    [InlineData("""{ "color": "Dark" }""")]    // P10: khong doc duoc -> da loai
    [InlineData("""{ "color": "#FF0000" }""")]
    [InlineData("""{ "color": 1 }""")]
    [InlineData("""{ "size": "Large" }""")]    // khong do -> khong dua vao
    [InlineData("""{ "size": "Medium" }""")]   // P14: khong phan biet duoc
    [InlineData("""{ "size": "ExtraLarge" }""")]
    [InlineData("""{ "bold": "yes" }""")]
    [InlineData("\"Accent\"")]
    public void Unsupported_appearance_values_are_reported_not_guessed(string appearanceJson)
    {
        var (config, error) = AppConfig.TryParse(V2WithAppearance(appearanceJson));

        Assert.Null(config);
        Assert.False(string.IsNullOrWhiteSpace(error?.ToString()));
    }

    public static TheoryData<CardColor, CardTextSize, bool> AllKnobs()
    {
        var data = new TheoryData<CardColor, CardTextSize, bool>();
        foreach (var color in Enum.GetValues<CardColor>())
            foreach (var size in Enum.GetValues<CardTextSize>())
                foreach (bool bold in new[] { true, false })
                    data.Add(color, size, bold);
        return data;
    }

    [Theory]
    [MemberData(nameof(AllKnobs))]
    public void Every_appearance_round_trips_per_place(CardColor color, CardTextSize size, bool bold)
    {
        var (config, _) = AppConfig.TryParse(GoldenCards.ConfigV2);
        var styled = new CardAppearance(color, size, bold);
        var changed = config! with { Places = [config.Places[0], config.Places[1] with { Appearance = styled }] };

        var (back, error) = AppConfig.TryParse(changed.Serialize());

        Assert.Null(error);
        Assert.Equal(CardAppearance.Default, back!.Places[0].EffectiveAppearance);
        Assert.Equal(styled, back.Places[1].EffectiveAppearance);
    }

    [Fact]
    public void Migrated_config_is_written_byte_for_byte_as_the_v3_golden()
    {
        var (config, _) = AppConfig.TryParse(GoldenCards.ConfigV2);

        Assert.Equal(Fixtures.Read(GoldenCards.ConfigFileName), config!.Serialize());
    }

    [Fact]
    public void Explicit_default_appearance_is_not_written()
    {
        var (config, _) = AppConfig.TryParse(GoldenCards.ConfigV2);
        var explicitDefault = config! with { Places = [.. config.Places.Select(p => p with { Appearance = new CardAppearance() })] };

        Assert.Equal(Fixtures.Read(GoldenCards.ConfigFileName), explicitDefault.Serialize());
        Assert.DoesNotContain("appearance", explicitDefault.Serialize());
    }

    [Fact]
    public void Non_default_appearance_is_written_with_enum_names()
    {
        var (config, _) = AppConfig.TryParse(GoldenCards.ConfigV2);
        var styled = config! with { Places = [config.Places[0] with { Appearance = new CardAppearance(CardColor.Accent, CardTextSize.Small, false) }] };

        string json = styled.Serialize();

        Assert.Contains("\"appearance\": {", json);
        Assert.Contains("\"color\": \"Accent\"", json);
        Assert.Contains("\"size\": \"Small\"", json);
        Assert.Contains("\"bold\": false", json);
    }
}
