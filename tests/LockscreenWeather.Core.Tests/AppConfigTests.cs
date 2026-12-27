namespace LockscreenWeather.Core.Tests;

// Seam 6: JSON config file in LocalState.
public class AppConfigTests
{
    private const string Tokyo = """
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
    public void Minimal_config_reads_place_and_uses_spec_default_metrics()
    {
        var (config, error) = AppConfig.TryParse(Tokyo);

        Assert.Null(error);
        var p = Assert.Single(config!.Places);
        Assert.Equal("tokyo", p.Id);
        Assert.Equal("Tokyo", p.DisplayName);
        Assert.Equal(35.6895, p.Latitude);
        Assert.Equal(139.6917, p.Longitude);
        Assert.Equal(TestMetrics.SpecDefaults, p.Metrics);
        Assert.Equal(TimeSpan.FromMinutes(30), config.RefreshInterval);
        // Schema v2: unit + language per place (the global v1 values are copied to the places).
        Assert.Equal(UiLanguage.Vietnamese, p.Language);
        Assert.Equal(TemperatureUnit.Celsius, p.Unit);
    }

    [Fact]
    public void Metrics_can_be_listed_per_place_by_name()
    {
        string json = Tokyo.Replace("\"timeZone\": \"Asia/Tokyo\"", "\"timeZone\": \"Asia/Tokyo\", \"metrics\": [\"Temperature\", \"UvIndex\"]");

        var (config, error) = AppConfig.TryParse(json);

        Assert.Null(error);
        Assert.Equal([Metric.Temperature, Metric.UvIndex], config!.Places[0].Metrics);
    }

    [Fact]
    public void Union_of_metrics_across_places_decides_the_request_variables()
    {
        string json = """
        { "places": [
            { "id": "a", "displayName": "A", "latitude": 1, "longitude": 1, "metrics": ["Temperature"] },
            { "id": "b", "displayName": "B", "latitude": 2, "longitude": 2, "metrics": ["UvIndex", "Temperature"] } ] }
        """;

        var (config, _) = AppConfig.TryParse(json);

        Assert.Equal([Metric.Temperature, Metric.UvIndex], config!.AllMetrics.OrderBy(m => m));
    }

    [Theory]
    [InlineData("{ khong phai json")]
    [InlineData("{ \"places\": [] }")]
    [InlineData("{ \"places\": [ { \"id\": \"x\", \"displayName\": \"\", \"latitude\": 1, \"longitude\": 1 } ] }")]
    [InlineData("{ \"places\": [ { \"id\": \"x\", \"displayName\": \"Mot cai ten dai hon hai muoi ky tu\", \"latitude\": 1, \"longitude\": 1 } ] }")]
    [InlineData("{ \"places\": [ { \"id\": \"x\", \"displayName\": \"X\", \"latitude\": 91, \"longitude\": 1 } ] }")]
    [InlineData("{ \"places\": [ { \"id\": \"x\", \"displayName\": \"X\", \"latitude\": 1, \"longitude\": 181 } ] }")]
    [InlineData("{ \"places\": [ { \"id\": \"\", \"displayName\": \"X\", \"latitude\": 1, \"longitude\": 1 } ] }")]
    [InlineData("{ \"places\": [ { \"id\": \"x\", \"displayName\": \"X\", \"latitude\": 1, \"longitude\": 1, \"metrics\": [\"Khong co\"] } ] }")]
    [InlineData("{ \"refreshMinutes\": 10, \"places\": [ { \"id\": \"x\", \"displayName\": \"X\", \"latitude\": 1, \"longitude\": 1 } ] }")]
    [InlineData("{ \"places\": [ { \"id\": \"x\", \"displayName\": \"X\", \"latitude\": 1, \"longitude\": 1 }, { \"id\": \"x\", \"displayName\": \"Y\", \"latitude\": 1, \"longitude\": 1 } ] }")]
    public void Invalid_config_is_reported_instead_of_throwing(string json)
    {
        var (config, error) = AppConfig.TryParse(json);

        Assert.Null(config);
        Assert.False(string.IsNullOrWhiteSpace(error?.ToString()));
    }

    [Fact]
    public void More_than_four_places_is_rejected()
    {
        string places = string.Join(",", Enumerable.Range(0, 5).Select(i =>
            $$"""{ "id": "p{{i}}", "displayName": "P{{i}}", "latitude": {{i}}, "longitude": {{i}} }"""));

        var (config, error) = AppConfig.TryParse($$"""{ "places": [{{places}}] }""");

        Assert.Null(config);
        Assert.Contains("4", error!.ToString());
    }

    [Theory]
    [InlineData(null, true)]   // never fetched
    [InlineData(-29, false)]   // fetched only 29 minutes ago
    [InlineData(-30, true)]    // a full interval
    public void Refresh_is_due_when_there_is_no_data_or_a_full_interval_has_passed(int? fetchedMinutesAgo, bool due)
    {
        var now = DateTimeOffset.Parse("2026-12-22T12:00:00Z");
        DateTimeOffset? last = fetchedMinutesAgo is null ? null : now.AddMinutes(fetchedMinutesAgo.Value);

        Assert.Equal(due, RefreshPolicy.IsDue(last, now, TimeSpan.FromMinutes(30)));
    }
}
