using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PotholeAlert.Api.Models;

namespace PotholeAlert.Api.Security;

public static class ApiRateLimiting
{
    // Program.cs hands us the rate limiter's settings object and we fill it in.
    public static void Configure(RateLimiterOptions options)
    {
        // The status code sent when a client is over its limit: 429 = "Too Many Requests".
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

        // Runs only when a request is rejected. We use it to send a clear error body
        // and tell the client how long to wait.
        options.OnRejected = async (context, cancellationToken) =>
        {
            // The limiter knows when the current minute ends. If it can tell us, we put the number of seconds
            // in the standard "Retry-After" header, so well-behaved apps know when to try again.
            if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            {
                context.HttpContext.Response.Headers.RetryAfter =
                    ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
            }

            context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            await context.HttpContext.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Too Many Requests",
                Detail = "You have exceeded your request limit. Wait and try again."
            }, cancellationToken);
        };

        // The "global limiter" runs for every request. For each request it decides which "partition"
        // (which separate counter) the request belongs to. Requests in the same partition share one limit.
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
        {
            // ApiKeyMiddleware stored the matched client on the request. "is not ApiClient client" checks
            // that something is there AND that it is an ApiClient, and if so names it "client".
            // If not (for example a request outside /v1), the request is not limited.
            if (httpContext.Items[ApiKeyMiddleware.ClientItemKey] is not ApiClient client)
            {
                return RateLimitPartition.GetNoLimiter("not-an-api-request");
            }

            // One counter PER CLIENT: the partition name is the client's Id.
            return RateLimitPartition.GetFixedWindowLimiter(
                client.Id.ToString(),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = client.RequestsPerMinute,  // requests allowed per window
                    Window = TimeSpan.FromMinutes(1),        // the counter resets every minute
                    QueueLimit = 0                           // 0 = reject immediately; don't make callers wait in a queue
                });
        });
    }
}