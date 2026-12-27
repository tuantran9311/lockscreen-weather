namespace LockscreenWeather.Core.Tests;

// doc cau hinh schema v1/v2 (don vi/ngon ngu theo tung dia diem, thu tu uu tien thong so), migrate tu v1.
public class ConfigSchemaTests
{
    // File cau hinh v1.
    private const string V1Tokyo = """
    {
      "places": [
        { "id": "tokyo", "displayName": "Tokyo", "latitude": 35.6895, "longitude": 139.6917, "timeZone": "Asia/Tokyo" }
      ],
      "unit": "Celsius",
      "language": "Vietnamese",
      "refreshMinutes": 30
    }
    """;

    [Fact]
    public void V1_config_migrates_keeping_tokyo_unchanged()
    {
        var (config, error) = AppConfig.TryParse(V1Tokyo);

        Assert.Null(error);
        Assert.Equal(AppConfig.CurrentSchemaVersion, config!.SchemaVersion);
        var tokyo = Assert.Single(config.Places);
        Assert.Equal(("tokyo", "Tokyo", 35.6895, 139.6917, "Asia/Tokyo"),
            (tokyo.Id, tokyo.DisplayName, tokyo.Latitude, tokyo.Longitude, tokyo.TimeZone));
        Assert.Equal(TemperatureUnit.Celsius, tokyo.Unit);
        Assert.Equal(UiLanguage.Vietnamese, tokyo.Language);
        Assert.Equal(AppConfig.DefaultMetrics, tokyo.Metrics);
        Assert.Equal(TimeSpan.FromMinutes(30), config.RefreshInterval);
    }

    [Fact]
    public void V1_global_unit_and_language_are_copied_into_every_place()
    {
        string json = """
        { "unit": "Fahrenheit", "language": "English", "places": [
            { "id": "a", "displayName": "A", "latitude": 1, "longitude": 1 },
            { "id": "b", "displayName": "B", "latitude": 2, "longitude": 2 } ] }
        """;

        var (config, _) = AppConfig.TryParse(json);

        Assert.All(config!.Places, p => Assert.Equal<(TemperatureUnit?, UiLanguage?)>((TemperatureUnit.Fahrenheit, UiLanguage.English), (p.Unit, p.Language)));
    }

    [Fact]
    public void V2_keeps_unit_language_and_metric_priority_per_place()
    {
        string json = """
        { "schemaVersion": 2, "refreshMinutes": 45, "places": [
            { "id": "a", "displayName": "A", "latitude": 1, "longitude": 1, "unit": "Fahrenheit", "language": "English",
              "metrics": ["Temperature", "PrecipitationChance", "HighLow", "UpdatedAt"] },
            { "id": "b", "displayName": "B", "latitude": 2, "longitude": 2, "unit": "Celsius", "language": "Vietnamese",
              "metrics": ["Temperature", "Wind"] } ] }
        """;

        var (config, error) = AppConfig.TryParse(json);

        Assert.Null(error);
        Assert.Equal(TimeSpan.FromMinutes(45), config!.RefreshInterval);
        Assert.Equal<(TemperatureUnit?, UiLanguage?)>((TemperatureUnit.Fahrenheit, UiLanguage.English), (config.Places[0].Unit, config.Places[0].Language));
        Assert.Equal([Metric.Temperature, Metric.PrecipitationChance, Metric.HighLow, Metric.UpdatedAt], config.Places[0].Metrics);
        Assert.Equal<(TemperatureUnit?, UiLanguage?)>((TemperatureUnit.Celsius, UiLanguage.Vietnamese), (config.Places[1].Unit, config.Places[1].Language));
    }

    [Fact]
    public void V2_allows_no_places_yet_because_the_app_starts_empty()
    {
        var (config, error) = AppConfig.TryParse("""{ "schemaVersion": 2, "places": [] }""");

        Assert.Null(error);
        Assert.Empty(config!.Places);
    }

    [Fact]
    public void Unknown_future_schema_is_reported_instead_of_guessed()
    {
        var (config, error) = AppConfig.TryParse("""{ "schemaVersion": 4, "places": [] }""");

        Assert.Null(config);
        Assert.Contains("4", error!.ToString());
    }

    [Fact]
    public void Serialized_config_round_trips_as_v3()
    {
        var (migrated, _) = AppConfig.TryParse(V1Tokyo);
        var second = migrated!.Places[0] with
        {
            Id = "bangkok", DisplayName = "Bangkok", Latitude = 13.754, Longitude = 100.5014, TimeZone = "Asia/Bangkok",
            Unit = TemperatureUnit.Fahrenheit, Language = UiLanguage.English,
            Metrics = [Metric.Temperature, Metric.Humidity, Metric.FeelsLike, Metric.UpdatedAt],
        };
        var config = migrated with { Places = [migrated.Places[0], second] };

        string json = config.Serialize();
        var (back, error) = AppConfig.TryParse(json);

        Assert.Null(error);
        Assert.Contains("\"schemaVersion\": 3", json);
        Assert.Equal(config.Places, back!.Places, PlaceComparer.Instance);
        Assert.Equal(config.RefreshInterval, back.RefreshInterval);
    }

    [Fact]
    public void Card_settings_always_include_the_data_time_line_even_if_the_file_turned_it_off()
    {
        string json = """
        { "schemaVersion": 2, "places": [
            { "id": "a", "displayName": "A", "latitude": 1, "longitude": 1, "metrics": ["Temperature"] } ] }
        """;
        var (config, _) = AppConfig.TryParse(json);

        var settings = config!.CardSettingsFor(config.Places[0], Screens.Vietnamese);

        Assert.Contains(Metric.UpdatedAt, settings.EnabledMetrics);
    }

    [Theory]
    [InlineData("""{ "schemaVersion": 2, "places": [ { "id": "a", "displayName": "A", "latitude": 1, "longitude": 1, "unit": "Kelvin" } ] }""")]
    [InlineData("""{ "schemaVersion": 2, "places": [ { "id": "a", "displayName": "", "latitude": 1, "longitude": 1 } ] }""")]
    [InlineData("""{ "schemaVersion": 2, "refreshMinutes": 61, "places": [] }""")]
    public void Invalid_v2_values_are_reported(string json)
    {
        var (config, error) = AppConfig.TryParse(json);

        Assert.Null(config);
        Assert.False(string.IsNullOrWhiteSpace(error?.ToString()));
    }

    private sealed class PlaceComparer : IEqualityComparer<PlaceConfig>
    {
        public static readonly PlaceComparer Instance = new();
        public bool Equals(PlaceConfig? a, PlaceConfig? b) =>
            a is not null && b is not null && a.Id == b.Id && a.DisplayName == b.DisplayName && a.Latitude == b.Latitude
            && a.Longitude == b.Longitude && a.TimeZone == b.TimeZone && a.Unit == b.Unit && a.Language == b.Language
            && a.Metrics.SequenceEqual(b.Metrics);
        public int GetHashCode(PlaceConfig p) => p.Id.GetHashCode();
    }
}
