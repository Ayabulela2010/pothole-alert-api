using System.Net;
using System.Threading.Tasks;

namespace PotholeAlert.Tests;

[Collection("Api")]
public class ApiClientStatusTests
{
    private readonly ApiFactory _factory;

    private const string NearbyUrl = "/v1/potholes/nearby?latitude=-26.2041&longitude=28.0473";

    public ApiClientStatusTests(ApiFactory factory)
    {
        _factory = factory;
        _factory.ResetDatabase();
    }

    [Fact]
    public async Task DisabledClient_IsRejectedImmediately()
    {
        var key = await _factory.RegisterApiClientAsync();
        var client = _factory.CreateHttpClientWithKey(key);

        // While active, the key works.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(NearbyUrl)).StatusCode);

        // Block the client in the database. The very next request, with the SAME valid key, must be refused.
        _factory.DeactivateAllApiClients();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(NearbyUrl)).StatusCode);
    }
}