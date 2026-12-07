// Gives us "UseSqlServer", the setting that says  "this database is SQL server"
using Microsoft.EntityFrameworkCore;

// gives us PotholeDbContext, the class we wrote in the data folder.
using PotholeAlert.Api.Data;

// Gives us ApiKeyMiddleware and ApiClientRegistrar from the Security folder.
using PotholeAlert.Api.Security;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

// Register the rate limiter and apply our settings from ApiRateLimiting.
builder.Services.AddRateLimiter(ApiRateLimiting.Configure);

// Database setup (start)

/*
 * Read the connection string named "PotholeDb" from the appsettings.json file.
 * If the name is missing or misspelled, stop immediately with an error message.
 */
var connectionString = builder.Configuration.GetConnectionString("PotholeDb")
    ?? throw new InvalidOperationException("Connection String 'PotholeDb' is not found in appsettings.json.");

// Registeer PotholeDbContext so any code that asks for one is given a ready-made, correctly configured copy.
builder.Services.AddDbContext<PotholeDbContext>(options =>
    options.UseSqlServer(
        connectionString, //where database is
        sqlOptions => sqlOptions.UseNetTopologySuite())); // turn on support for geography/Point types, which we need for the pothole location

//Database setup (end)

var app = builder.Build();

// The "create-client" command.
// Run it as:  dotnet run --project src/PotholeAlert.Api -- create-client "App name" [requestsPerMinute]
// Everything after the lone "--" is passed to our program in the "args" list.
// If the first argument is "create-client", we register a client, print its key, and exit
// WITHOUT starting the web server.
if (args.Length > 0 && args[0] == "create-client")
{
    // The name is the second argument. If it is missing, explain how to use the command and stop.
    if (args.Length < 2)
    {
        Console.WriteLine("Usage: create-client \"App name\" [requestsPerMinute]");
        Environment.ExitCode = 1;   // a non-zero exit code means "something went wrong"
        return;                     // leave the program here
    }

    // The rate limit is optional. TryParse returns true and fills "limit" only if the text is a whole number.
    // If the third argument is missing or isn't a number, we fall back to 60.
    int limit = 60;
    if (args.Length > 2 && int.TryParse(args[2], out int parsedLimit))
    {
        limit = parsedLimit;
    }

    // A "scope" is the short-lived container that hands out a database context.
    // "using" disposes of it (cleans up) automatically when we leave the block.
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<PotholeDbContext>();

    // .GetAwaiter().GetResult() waits for the async method to finish, because this part isn't async.
    var (client, key) = ApiClientRegistrar.CreateAsync(db, args[1], limit).GetAwaiter().GetResult();

    Console.WriteLine($"Created client: {client.Name}");
    Console.WriteLine($"Rate limit:     {client.RequestsPerMinute} requests per minute");
    Console.WriteLine($"Key prefix:     {client.KeyPrefix}");
    Console.WriteLine();
    Console.WriteLine($"API key:        {key}");
    Console.WriteLine();
    Console.WriteLine("Copy the key now. It is not stored anywhere and cannot be shown again.");
    return;
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// Check the X-API-Key header on every /v1 request BEFORE it reaches a controller.
// Order matters: requests pass through these lines from top to bottom.
app.UseMiddleware<ApiKeyMiddleware>();

// Count each request against the calling client's limit.
// This MUST come after the API key check, which is what tells us who the client is.
app.UseRateLimiter();

app.UseAuthorization();

app.MapControllers();

// Start the web server and keep running until the program is stopped.
app.Run();

// Lets the test project refer to this program by name (WebApplicationFactory<Program>).
// Programs written with top-level statements are hidden from other projects until we declare this.
public partial class Program { }