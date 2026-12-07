using System.Net;
using System.Threading.Tasks;

namespace PotholeAlert.Tests;

[Collection("Api")]   // join the shared collection from ApiCollection.cs
public class ApiKeyEndpointTests
{
    private readonly ApiFactory _factory;

    private const string NearbyUrl = "/v1/potholes/nearby?latitude=-26.2041&longitude=28.0473";

    // xUnit creates a NEW instance of this class for every test, so this constructor
    // runs before each one: the shared factory is handed in, and we wipe the test database.
    public ApiKeyEndpointTests(ApiFactory factory)
    {
        _factory = factory;
        _factory.ResetDatabase();
    }

    [Fact]
    public async Task Request_WithoutKey_Returns401()
    {
        var client = _factory.CreateClient();   // no key header

        var response = await client.GetAsync(NearbyUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Request_WithWrongKey_Returns401()
    {
        var client = _factory.CreateHttpClientWithKey("pk_this_key_does_not_exist");

        var response = await client.GetAsync(NearbyUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Request_WithValidKey_Returns200()
    {
        var key = await _factory.RegisterApiClientAsync();
        var client = _factory.CreateHttpClientWithKey(key);

        var response = await client.GetAsync(NearbyUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task NonApiPath_DoesNotNeedAKey()
    {
        // The OpenAPI document is outside /v1, so the key check must leave it alone.
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}