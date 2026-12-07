using System;
using System.Net;
using System.Net.Http.Json;   // gives us PostAsJsonAsync and ReadFromJsonAsync

namespace PotholeAlert.Tests;

[Collection("Api")]
public class ReportPotholeEndpointTests
{
    private readonly ApiFactory _factory;

    // The shape of a pothole as an outside app sees it in the JSON response.
    // JSON names are camelCase ("latitude"); the reader below matches them ignoring case.
    private record PotholeView(
        Guid Id,
        double Latitude,
        double Longitude,
        double? HeadingDegrees,
        string Status,
        int ConfirmCount,
        int DismissCount);

    // A real spot in Johannesburg that all tests build on.
    private const double Lat = -26.2041;
    private const double Lon = 28.0473;

    public ReportPotholeEndpointTests(ApiFactory factory)
    {
        _factory = factory;
        _factory.ResetDatabase();   // every test starts with empty tables
    }

    // Registers a fresh API client and returns an HTTP client carrying its key.
    private async Task<HttpClient> CreateAuthorizedClientAsync()
    {
        var key = await _factory.RegisterApiClientAsync();
        return _factory.CreateHttpClientWithKey(key);
    }

    // Sends one pothole report. The anonymous object becomes the JSON body:
    // {"latitude": ..., "longitude": ..., "headingDegrees": ...}
    private static Task<HttpResponseMessage> ReportAsync(
        HttpClient client, double latitude, double longitude, double? heading = null)
    {
        return client.PostAsJsonAsync("/v1/potholes", new { latitude, longitude, headingDegrees = heading });
    }

    // ===================== Creating =====================

    [Fact]
    public async Task Report_NewPothole_Returns201WithLocationAndReportedStatus()
    {
        var client = await CreateAuthorizedClientAsync();

        var response = await ReportAsync(client, Lat, Lon, heading: 90);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var pothole = await response.Content.ReadFromJsonAsync<PotholeView>();
        Assert.NotNull(pothole);
        Assert.Equal("Reported", pothole.Status);
        Assert.Equal(0, pothole.ConfirmCount);
        Assert.Equal(90, pothole.HeadingDegrees);

        // A 201 must say where the new resource lives.
        Assert.NotNull(response.Headers.Location);
        Assert.EndsWith($"/v1/potholes/{pothole.Id}", response.Headers.Location.ToString());
    }

    [Fact]
    public async Task Report_ThenGetById_ReturnsTheSamePothole()
    {
        var client = await CreateAuthorizedClientAsync();
        var created = await (await ReportAsync(client, Lat, Lon, heading: 90))
            .Content.ReadFromJsonAsync<PotholeView>();

        var response = await client.GetAsync($"/v1/potholes/{created!.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var fetched = await response.Content.ReadFromJsonAsync<PotholeView>();
        Assert.Equal(created.Id, fetched!.Id);
        // Coordinates go through SQL Server's geography type and must come back unchanged.
        Assert.Equal(Lat, fetched.Latitude, precision: 6);
        Assert.Equal(Lon, fetched.Longitude, precision: 6);
    }

    // ===================== Merging nearby reports =====================

    [Fact]
    public async Task Report_FewMetresAwayWithSimilarHeading_IsMergedAsAConfirmation()
    {
        var client = await CreateAuthorizedClientAsync();
        var first = await (await ReportAsync(client, Lat, Lon, heading: 90))
            .Content.ReadFromJsonAsync<PotholeView>();

        // 0.00004 degrees of latitude is about 4.5 metres: well inside the 15 m merge radius.
        // Heading 100 is within 45 degrees of 90.
        var secondResponse = await ReportAsync(client, Lat + 0.00004, Lon, heading: 100);

        // 200 OK (not 201 Created): nothing new was created.
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
        var second = await secondResponse.Content.ReadFromJsonAsync<PotholeView>();
        Assert.Equal(first!.Id, second!.Id);
        Assert.Equal(1, second.ConfirmCount);
        Assert.Equal("Confirmed", second.Status);
    }

    [Fact]
    public async Task Report_FarApart_CreatesTwoSeparatePotholes()
    {
        var client = await CreateAuthorizedClientAsync();
        var first = await (await ReportAsync(client, Lat, Lon, heading: 90))
            .Content.ReadFromJsonAsync<PotholeView>();

        // 0.001 degrees of latitude is about 111 metres: far outside the merge radius.
        var secondResponse = await ReportAsync(client, Lat + 0.001, Lon, heading: 90);

        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);
        var second = await secondResponse.Content.ReadFromJsonAsync<PotholeView>();
        Assert.NotEqual(first!.Id, second!.Id);
    }

    [Fact]
    public async Task Report_SameSpotButOppositeDirection_CreatesTwoSeparatePotholes()
    {
        var client = await CreateAuthorizedClientAsync();
        var first = await (await ReportAsync(client, Lat, Lon, heading: 90))
            .Content.ReadFromJsonAsync<PotholeView>();

        // Same position, but 270 is the opposite direction (the other side of the road), so no merge.
        var secondResponse = await ReportAsync(client, Lat, Lon, heading: 270);

        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);
        var second = await secondResponse.Content.ReadFromJsonAsync<PotholeView>();
        Assert.NotEqual(first!.Id, second!.Id);
    }

    // ===================== Validation and 404s =====================

    [Fact]
    public async Task Report_LatitudeOutOfRange_Returns400()
    {
        var client = await CreateAuthorizedClientAsync();

        var response = await ReportAsync(client, latitude: 95, longitude: Lon);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Report_MissingLongitude_Returns400()
    {
        var client = await CreateAuthorizedClientAsync();

        // A body with no "longitude" at all. The field is marked "required" in the request class.
        var response = await client.PostAsJsonAsync("/v1/potholes", new { latitude = Lat });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetById_UnknownId_Returns404()
    {
        var client = await CreateAuthorizedClientAsync();

        var response = await client.GetAsync($"/v1/potholes/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetById_IdThatIsNotAGuid_Returns404()
    {
        var client = await CreateAuthorizedClientAsync();

        // The route is "{id:guid}", so text that isn't a GUID matches no endpoint at all.
        var response = await client.GetAsync("/v1/potholes/not-a-guid");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}