namespace LockscreenWeather.Core.Tests;

// Seam 2: GeocodingClient.SearchAsync on recorded real responses.
public class GeocodingClientTests
{
    [Fact]
    public async Task Search_by_vietnamese_name_returns_places_with_coordinates_time_zone_and_region()
    {
        var http = new FakeHttpHandler().RespondWithFixture("geocoding-bangkok-vi.json");
        var client = new GeocodingClient(new HttpClient(http));

        var places = await client.SearchAsync("Bangkok", language: "vi");

        Assert.Equal(5, places.Count);
        var first = places[0];
        Assert.Equal("Bangkok", first.Name);
        Assert.Equal(13.75398, first.Latitude);
        Assert.Equal(100.50144, first.Longitude);
        Assert.Equal("Asia/Bangkok", first.TimeZoneId);
        Assert.Equal("Thái Lan", first.Country);
        Assert.Equal("Bangkok", first.Admin1);
        Assert.Equal("Đông Java", places[1].Admin1);
    }

    [Fact]
    public async Task Search_sends_the_name_encoded_with_language_and_result_count()
    {
        var http = new FakeHttpHandler().RespondWithFixture("geocoding-bangkok-vi.json");
        var client = new GeocodingClient(new HttpClient(http));

        await client.SearchAsync("Băng Cốc", language: "vi", count: 5);

        var uri = Assert.Single(http.Requests);
        Assert.Equal("geocoding-api.open-meteo.com", uri.Host);
        string q = Uri.UnescapeDataString(uri.Query);
        Assert.Contains("name=Băng Cốc", q);
        Assert.Contains("language=vi", q);
        Assert.Contains("count=5", q);
    }

    [Fact]
    public async Task Search_with_no_match_returns_an_empty_list()
    {
        // Open-Meteo leaves out the "results" field altogether when nothing is found (see the fixture).
        var http = new FakeHttpHandler().RespondWithFixture("geocoding-empty.json");
        var client = new GeocodingClient(new HttpClient(http));

        var places = await client.SearchAsync("zzqxnotaplacezz", language: "en");

        Assert.Empty(places);
    }
}
