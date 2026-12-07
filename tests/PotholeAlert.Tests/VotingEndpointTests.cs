using System;
using System.Net;
using System.Threading.Tasks;
using static PotholeAlert.Tests.PotholeApi;

namespace PotholeAlert.Tests;

[Collection("Api")]
public class VotingEndpointTests
{
    private readonly ApiFactory _factory;

    public VotingEndpointTests(ApiFactory factory)
    {
        _factory = factory;
        _factory.ResetDatabase();
    }

    private async Task<HttpClient> CreateAuthorizedClientAsync()
    {
        var key = await _factory.RegisterApiClientAsync();
        return _factory.CreateHttpClientWithKey(key);
    }

    // ===================== Confirm =====================

    [Fact]
    public async Task Confirm_PromotesReportedPotholeToConfirmed()
    {
        var client = await CreateAuthorizedClientAsync();
        var pothole = await client.ReportAndReadAsync(Lat, Lon);

        var response = await client.ConfirmAsync(pothole.Id);

        Assert.True(response.IsSuccessStatusCode);
        // Check the stored result by fetching the pothole again, rather than trusting the reply alone.
        var fetched = await client.GetPotholeAsync(pothole.Id);
        Assert.Equal("Confirmed", fetched.Status);
        Assert.Equal(1, fetched.ConfirmCount);
    }

    [Fact]
    public async Task Confirm_UnknownId_Returns404()
    {
        var client = await CreateAuthorizedClientAsync();

        var response = await client.ConfirmAsync(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Confirm_ExpiredPothole_Returns409()
    {
        var client = await CreateAuthorizedClientAsync();
        var pothole = await client.ReportAndReadAsync(Lat, Lon);
        await client.DismissAsync(pothole.Id);
        await client.DismissAsync(pothole.Id);   // now Expired

        var response = await client.ConfirmAsync(pothole.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // ===================== Dismiss =====================

    [Fact]
    public async Task Dismiss_Once_KeepsThePotholeActive()
    {
        var client = await CreateAuthorizedClientAsync();
        var pothole = await client.ReportAndReadAsync(Lat, Lon);

        await client.DismissAsync(pothole.Id);

        var fetched = await client.GetPotholeAsync(pothole.Id);
        Assert.Equal(1, fetched.DismissCount);
        Assert.Equal("Reported", fetched.Status);   // one "it's gone" vote isn't enough
    }

    [Fact]
    public async Task Dismiss_Twice_ExpiresAnUnconfirmedPothole()
    {
        var client = await CreateAuthorizedClientAsync();
        var pothole = await client.ReportAndReadAsync(Lat, Lon);

        await client.DismissAsync(pothole.Id);
        await client.DismissAsync(pothole.Id);

        var fetched = await client.GetPotholeAsync(pothole.Id);
        Assert.Equal(2, fetched.DismissCount);
        Assert.Equal("Expired", fetched.Status);
    }

    [Fact]
    public async Task Dismiss_UnknownId_Returns404()
    {
        var client = await CreateAuthorizedClientAsync();

        var response = await client.DismissAsync(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Dismiss_AlreadyExpiredPothole_Returns409()
    {
        var client = await CreateAuthorizedClientAsync();
        var pothole = await client.ReportAndReadAsync(Lat, Lon);
        await client.DismissAsync(pothole.Id);
        await client.DismissAsync(pothole.Id);   // now Expired

        var response = await client.DismissAsync(pothole.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Dismissals_MustOutnumberConfirmations_BeforeAPotholeExpires()
    {
        var client = await CreateAuthorizedClientAsync();
        var pothole = await client.ReportAndReadAsync(Lat, Lon);
        await client.ConfirmAsync(pothole.Id);
        await client.ConfirmAsync(pothole.Id);   // 2 confirmations

        await client.DismissAsync(pothole.Id);
        await client.DismissAsync(pothole.Id);   // 2 dismissals: equal to the confirmations, NOT more

        var stillThere = await client.GetPotholeAsync(pothole.Id);
        Assert.Equal("Confirmed", stillThere.Status);

        await client.DismissAsync(pothole.Id);   // 3 dismissals now outnumber 2 confirmations

        var gone = await client.GetPotholeAsync(pothole.Id);
        Assert.Equal("Expired", gone.Status);
    }
}