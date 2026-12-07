using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PotholeAlert.Api.Data;
using PotholeAlert.Api.Security;
using System;
using System.Threading.Tasks;

namespace PotholeAlert.Tests;

// Starts our real API inside the test process. WebApplicationFactory<Program> does the work:
// it runs Program.cs, but keeps the server in memory instead of opening a network port.
public class ApiFactory : WebApplicationFactory<Program>
{
    // A DIFFERENT database from the real one. Tests delete rows from it, so it must never be the real one.
    private const string TestConnectionString =
        "Server=.\\SQLEXPRESS06;Database=PotholeAlertTests;Trusted_Connection=True;TrustServerCertificate=True";

    public ApiFactory()
    {
        // Program.cs reads the connection string from configuration. Environment variables beat appsettings.json,
        // so setting this one makes the API use the test database. "__" stands for ":" in the setting's name
        // (ConnectionStrings:PotholeDb). We set it BEFORE touching Services, which is what starts the API.
        Environment.SetEnvironmentVariable("ConnectionStrings__PotholeDb", TestConnectionString);

        // Keep test output readable: show only warnings and errors from EF Core (hides the SQL logging).
        Environment.SetEnvironmentVariable("Logging__LogLevel__Microsoft.EntityFrameworkCore", "Warning");

        // Create the test database if it doesn't exist and apply all migrations (tables and spatial index).
        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<PotholeDbContext>().Database.Migrate();
    }

    // Empties the test database so every test starts from a known, blank state.
    public void ResetDatabase()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PotholeDbContext>();

        db.Potholes.ExecuteDelete();
        db.ApiClients.ExecuteDelete();
    }

    // Registers a new API client in the test database and returns its key.
    // Same code path as the real create-client command, so we test that too.
    public async Task<string> RegisterApiClientAsync(string name = "Test client", int requestsPerMinute = 600)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PotholeDbContext>();

        var (_, key) = await ApiClientRegistrar.CreateAsync(db, name, requestsPerMinute);
        return key;
    }

    // NEW: switches every client in the test database off (IsActive = false), like an admin blocking them.
    // ExecuteUpdate runs one "UPDATE ... SET IsActive = 0" statement directly in the database.
    public void DeactivateAllApiClients()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PotholeDbContext>();

        db.ApiClients.ExecuteUpdate(setters => setters.SetProperty(c => c.IsActive, false));
    }

    // An HTTP client talking to the in-memory API, with the X-API-Key header already set on every request.
    public HttpClient CreateHttpClientWithKey(string key)
    {
        var client = CreateClient();   // CreateClient() comes from WebApplicationFactory
        client.DefaultRequestHeaders.Add(ApiKeyMiddleware.HeaderName, key);
        return client;
    }
}