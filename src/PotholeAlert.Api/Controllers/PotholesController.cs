// ControllerBase, [ApiController], [Route], [HttpPost], and ActionResult come from here.
using Microsoft.AspNetCore.Mvc;

// Provides Coordinate, GeometryFactory and PrecisionModel, used to build the map point.
using NetTopologySuite.Geometries;

// The database context, the request/response classes and th entity.
using PotholeAlert.Api.Data;
using PotholeAlert.Api.Dtos;
using PotholeAlert.Api.Models;

namespace PotholeAlert.Api.Controllers;

/*
 * [ApiController] switches on API behaviour. The one we rely on: if the incoming data breaks a rule
 * we declared (a missing "required" field, or a latitude outside -90..90), ASP.NET automatically
 * replies "400 Bad Request" with an explanation, and our method below never runs.
 */
[ApiController]

// Every action in this class lives under the address /v1/potholes.
[Route("v1/potholes")]

/*
 * "ControllerBase" is the standard base class for API controllers. it gives us helpers
 * such as Created(...). (Don't use "Controller": that one adds features for web pages.)
 */
public class PotholesController : ControllerBase
{
    /*
     * GPS coordinates use a coordinate system with the ID 4326 (known as WGS 84).
     * A GeometryFactory creates map shapes that are labelled with that system.
     * "static readonly" means we create it once and share it, and nothing can replace it.
     * PrecisionModel() = keep full decimal precision.
     */
    private static readonly GeometryFactory GeometryFactory = new GeometryFactory(new PrecisionModel(), 4326);

    /*
     * Our link to the database. "readonly" mean it is set once, in the constructor, and never changed.
     * The leading underscore is a common naming habit for private fields.
     */
    private readonly PotholeDbContext _db;

    /*
     * Constructor. We never create this controller ourselves: for each request, ASP.NET creates it
     * and sees that it needs a PotholeDbContext. It knows how to build one, because Program.cs
     * registered it with AddDbContext, so it supplies one here ("dependency injection")
     */
    public PotholesController(PotholeDbContext db)
    {
        _db = db;
    }

    /*
     * [HttpPost] means this method answers POST requests to /v1/potholes.
     * "async Task<...>" means the method can wait for the database without blocking the server
     * from handling other request in the meantime. Every "await" inside is such a wait.
     * ActionResult<PotholeResponse> means: reply with either a PotholeResponse or an HTTP status.
     * "request" is filled in automatically from the JSON body the app sent.
     */
    [HttpPost]
    public async Task<ActionResult<PotholeResponse>> Create(CreatePotholeRequest request)
    {
        // Capture one timestamp (UTC) so CreatedAt and LastConfirmedAt are identical for a new pothole.
        var now = DateTime.UtcNow;

        // Build the database object from the request.
        var pothole = new Pothole
        {
            /*
             * IMPORTANT: Coordinate takes (X, Y), and X is LONGITUDE and Y is LATITUDE.
             * That is why longitude comes first here.
             */
            Location = GeometryFactory.CreatePoint(new Coordinate(request.Longitude, request.Latitude)),

            // Copied as-is (may be null if the app didn't send a heading).
            HeadingDegrees = request.HeadingDegrees,

            // A new report always starts as Reported with 0 confirmations.
            // We set these ourselves, so a calller can never choose them.
            Status = PotholeStatus.Reported,
            ConfirmCount = 0,

            // The report counts as the first sighting, so both times start as "now"
            CreatedAt = now,
            LastConfirmedAt = now
        };

        // Tell Entity Framework "this is a new row". This is also when it gives the pothole its Id.
        _db.Potholes.Add(pothole);

        // Actually write it to SQL Server (an INSERT). Nothing is saved until this line runs.
        await _db.SaveChangesAsync();

        // Convert the saved pothole to the response shape (latitude/longitude instead of a Point)
        var response = PotholeResponse.FromEntity(pothole);

        /*
         * Reply "201 Created", the standard answer when something new was created.
         * The first value is the address where the new pothole will be found. That address
         * doesn't exist yet; we build it in a later step. The second value is the response body.
         */
        return Created($"/v1/potholes/{pothole.Id}", response);
    }

}