using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PotholeAlert.Api.Data;
using System.Threading.Tasks;

namespace PotholeAlert.Api.Security;

public class ApiKeyMiddleware
{
    // The header clients must send, e.g.  X-API-Key: pk_abc123...
    public const string HeaderName = "X-API-Key";

    // The name under which we attach the matched ApiClient to the current request,
    // so later code (the rate limiter in Step 29) can read it.
    public const string ClientItemKey = "ApiClient";

    // "RequestDelegate" is the next piece in the chain. Calling it passes the request on.
    private readonly RequestDelegate _next;

    // ASP.NET Core gives us "next" automatically when it builds the chain.
    public ApiKeyMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    // Runs once per request. We ask for the database context here (not in the constructor)
    // because the context lives only for one request, while the middleware object lives for the whole app.
    public async Task InvokeAsync(HttpContext context, PotholeDbContext db)
    {
        // Only protect the API itself. Anything not under /v1 passes straight through.
        if (!context.Request.Path.StartsWithSegments("/v1"))
        {
            await _next(context);
            return;
        }

        // Step 1: read the header. TryGetValue is false when the header isn't there at all.
        if (!context.Request.Headers.TryGetValue(HeaderName, out var providedKey)
            || string.IsNullOrWhiteSpace(providedKey))
        {
            await RejectAsync(context, $"Missing API key. Send it in the {HeaderName} header.");
            return;
        }

        // Step 2: hash what the caller sent and look for a matching, active client.
        // We compare HASHES, since the real key is not stored anywhere.
        // AsNoTracking: we only read this row, so EF doesn't need to watch it for changes (a little faster).
        string hash = ApiKeyGenerator.Hash(providedKey.ToString());
        var client = await db.ApiClients
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.KeyHash == hash && c.IsActive);

        if (client is null)
        {
            // Same message for "unknown key" and "disabled client", so callers can't use
            // the response to find out which keys exist.
            await RejectAsync(context, "Invalid API key.");
            return;
        }

        // Step 3: remember who is calling, then pass the request on to the controller.
        context.Items[ClientItemKey] = client;
        await _next(context);
    }

    // Stops the request with a 401 and a standard "problem details" JSON body,
    // the same error shape our controllers already use.
    private static async Task RejectAsync(HttpContext context, string detail)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = "Unauthorized",
            Detail = detail
        });
    }
}