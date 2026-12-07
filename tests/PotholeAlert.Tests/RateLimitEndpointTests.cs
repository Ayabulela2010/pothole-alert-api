using System.Net;
using System.Threading.Tasks;

namespace PotholeAlert.Tests;

[Collection("Api")]
public class RateLimitEndpointTests
{
    private readonly ApiFactory _factory;

    private const string NearbyUrl = "/v1/potholes/nearby?latitude=-26.2041&longitude=28.0473";

    public RateLimitEndpointTests(ApiFactory factory)
    {
        _factory = factory;
        _factory.ResetDatabase();
    }

    [Fact]
    public async Task Client_OverItsLimit_Gets429WithRetryAfter()
    {
        // A client allowed only 3 requests per minute.
        var key = await _factory.RegisterApiClientAsync("Limited client", requestsPerMinute: 3);
        var client = _factory.CreateHttpClientWithKey(key);

        // The first 3 requests are within the limit.
        for (int i = 1; i <= 3; i++)
        {
            var allowed = await client.GetAsync(NearbyUrl);
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        }

        // The 4th is over it.
        var rejected = await client.GetAsync(NearbyUrl);

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);

        // The Retry-After header must tell the client how many seconds to wait (within one minute).
        var retryAfter = rejected.Headers.RetryAfter?.Delta;
        Assert.NotNull(retryAfter);
        Assert.InRange(retryAfter.Value.TotalSeconds, 1, 60);
    }

    [Fact]
    public async Task Limits_AreCountedSeparatelyForEachClient()
    {
        var firstKey = await _factory.RegisterApiClientAsync("First client", requestsPerMinute: 1);
        var secondKey = await _factory.RegisterApiClientAsync("Second client", requestsPerMinute: 1);
        var first = _factory.CreateHttpClientWithKey(firstKey);
        var second = _factory.CreateHttpClientWithKey(secondKey);

        // The first client uses its single request, and is then blocked.
        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync(NearbyUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await first.GetAsync(NearbyUrl)).StatusCode);

        // The second client is unaffected: it still has its own request left.
        Assert.Equal(HttpStatusCode.OK, (await second.GetAsync(NearbyUrl)).StatusCode);
    }
}