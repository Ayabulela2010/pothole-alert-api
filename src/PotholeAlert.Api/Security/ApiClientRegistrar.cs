using PotholeAlert.Api.Data;
using PotholeAlert.Api.Models;
using System;
using System.Threading.Tasks;

namespace PotholeAlert.Api.Security;

public static class ApiClientRegistrar
{
    // Registers a new client and returns the saved row together with the full key.
    // The return type "(ApiClient Client, string Key)" is a tuple: two values returned together,
    // each with a name. The caller can then write result.Client and result.Key.
    // "Task<...>" and "async" are because saving to the database is asynchronous (the thread isn't blocked while we wait).
    public static async Task<(ApiClient Client, string Key)> CreateAsync(
        PotholeDbContext db,
        string name,
        int requestsPerMinute = 60)   // "= 60" is the default if the caller doesn't say
    {
        // Refuse bad input up front, with a clear message, rather than failing later in the database.
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A client name is required.", nameof(name));
        }

        // The column holds at most 100 characters (Step 26).
        if (name.Trim().Length > 100)
        {
            throw new ArgumentException("A client name can be at most 100 characters.", nameof(name));
        }

        // A limit of zero or less would block the client permanently.
        if (requestsPerMinute < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(requestsPerMinute), "The rate limit must be at least 1 request per minute.");
        }

        // Make a new key. We keep generated.Key only in memory, to return it below.
        var generated = ApiKeyGenerator.Generate();

        var client = new ApiClient
        {
            Name = name.Trim(),
            KeyHash = generated.Hash,        // only the hash is stored
            KeyPrefix = generated.Prefix,
            RequestsPerMinute = requestsPerMinute,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        db.ApiClients.Add(client);
        await db.SaveChangesAsync();

        // This is the only moment the full key exists outside the caller's memory.
        return (client, generated.Key);
    }
}