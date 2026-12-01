// Gives us "UseSqlServer", the setting that says  "this database is SQL server"
using Microsoft.EntityFrameworkCore;

// gives us PotholeDbContext, the class we wrote in the data folder.
using PotholeAlert.Api.Data;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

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

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
