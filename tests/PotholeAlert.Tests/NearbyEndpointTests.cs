using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using static PotholeAlert.Tests.PotholeApi;   // lets us write Lat and Lon instead of PotholeApi.Lat

namespace PotholeAlert.Tests;

[Collection("Api")]
public class NearbyEndpointTests
{
    private readonly ApiFactory _factory;

    public NearbyEndpointTests(ApiFactory factory)
    {
        _factory = factory;
        _factory.ResetDatabase();
    }

    private async Task<HttpClient> CreateAuthorizedClientAsync()
    {
        var key = await _factory.RegisterApiClientAsync();
        return _factory.CreateHttpClientWithKey(key);
    }

    // Reminder: 0.001 degrees of latitude is about 111 metres.

    [Fact]
    public async Task Nearby_ReturnsOnlyPotholesWithinTheRadius()
    {
        var client = await CreateAuthorizedClientAsync();
        var atTheDriver = await client.ReportAndReadAsync(Lat, Lon);            // 0 m away
        var oneBlockAway = await client.ReportAndReadAsync(Lat + 0.001, Lon);   // about 111 m away
        await client.ReportAndReadAsync(Lat + 0.01, Lon);                       // about 1.1 km away

        var results = await client.NearbyAsync(Lat, Lon, radiusMeters: 500);

        // Only the first two are within 500 m.
        Assert.Equal(2, results.Count);
        Assert.Contains(results, p => p.Id == atTheDriver.Id);
        Assert.Contains(results, p => p.Id == oneBlockAway.Id);
    }

    [Fact]
    public async Task Nearby_ReturnsNearestFirst()
    {
        var client = await CreateAuthorizedClientAsync();
        // Reported in a scrambled order on purpose, so the order we get back can't be "order of creation".
        var farthest = await client.ReportAndReadAsync(Lat + 0.002, Lon);    // about 222 m
        var nearest = await client.ReportAndReadAsync(Lat + 0.0005, Lon);    // about 55 m
        var middle = await client.ReportAndReadAsync(Lat + 0.001, Lon);      // about 111 m

        var results = await client.NearbyAsync(Lat, Lon);

        var expectedOrder = new List<Guid> { nearest.Id, middle.Id, farthest.Id };
        Assert.Equal(expectedOrder, results.Select(p => p.Id).ToList());
    }

    [Fact]
    public async Task Nearby_WithHeading_SkipsPotholesFacingTheOtherWay()
    {
        var client = await CreateAuthorizedClientAsync();
        // About 22 m apart from each other, so the 15 m merge rule never combines them.
        var sameDirection = await client.ReportAndReadAsync(Lat + 0.0002, Lon, heading: 90);
        var oppositeDirection = await client.ReportAndReadAsync(Lat + 0.0004, Lon, heading: 270);
        var unknownDirection = await client.ReportAndReadAsync(Lat + 0.0006, Lon);   // no heading recorded

        var results = await client.NearbyAsync(Lat, Lon, radiusMeters: 500, headingDegrees: 90);

        // A pothole with an unknown heading is kept: we can't rule it out, so we warn.
        Assert.Equal(2, results.Count);
        Assert.Contains(results, p => p.Id == sameDirection.Id);
        Assert.Contains(results, p => p.Id == unknownDirection.Id);
        Assert.DoesNotContain(results, p => p.Id == oppositeDirection.Id);
    }

    [Fact]
    public async Task Nearby_DoesNotReturnExpiredPotholes()
    {
        var client = await CreateAuthorizedClientAsync();
        var pothole = await client.ReportAndReadAsync(Lat, Lon);

        // Two dismissals expire a pothole nobody has confirmed.
        (await client.DismissAsync(pothole.Id)).EnsureSuccessStatusCode();
        (await client.DismissAsync(pothole.Id)).EnsureSuccessStatusCode();

        var results = await client.NearbyAsync(Lat, Lon);

        Assert.Empty(results);
    }

    // One test method run once per row below: each row is a bad query that must be refused.
    [Theory]
    [InlineData("?longitude=28.0473")]                                        // latitude missing
    [InlineData("?latitude=-26.2041")]                                        // longitude missing
    [InlineData("?latitude=95&longitude=28.0473")]                            // latitude out of range
    [InlineData("?latitude=-26.2041&longitude=28.0473&radiusMeters=5")]       // radius below the minimum of 10
    [InlineData("?latitude=-26.2041&longitude=28.0473&radiusMeters=6000")]    // radius above the maximum of 5000
    public async Task Nearby_InvalidQuery_Returns400(string query)
    {
        var client = await CreateAuthorizedClientAsync();

        var response = await client.GetAsync("/v1/potholes/nearby" + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}