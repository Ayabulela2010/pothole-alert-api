// ControllerBase, [ApiController], [Route], [HttpPost], and ActionResult come from here.
using Microsoft.AspNetCore.Mvc;

// provides ToListAsync() and the other async database helpers.
using Microsoft.EntityFrameworkCore;

// Provides Coordinate, GeometryFactory and PrecisionModel, used to build the map point.
using NetTopologySuite.Geometries;

// The database context, the request/response classes and th entity.
using PotholeAlert.Api.Data;
using PotholeAlert.Api.Dtos;
using PotholeAlert.Api.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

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
     * The most potholes one "nearby" request may return. "const" = a fixed value that never changes.
     * It stops a single request from pulling back thousands of rows.
     */
    private const int MaxNearbyResults = 50;

    // how far (in degrees) a pothole's heading may differ from the driver's heading
    // and still count as "same direction". 45 allows for GPS noise and gentle bends,
    // while still excluding oncoming traffic (about 180 degrees) and cross streets (about 90 degrees).
    private const double HeadingToleranceDegrees = 45.0;

    // How many confirmation (from drivers othe than the reporter) a pothole needs 
    // before its status changes from Reported to confirmed.
    private const int ConfirmationsNeeded = 1;

    // The minimum number of dismissals before a pothole can expire.
    // (It must also have MORE dismissals than confirmation)
    private const int DismissalsToExpire = 2;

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
        // return Created($"/v1/potholes/{pothole.Id}", response);


        // Changed: "CreatedAtAction" builds the address of the new pothole for us, using the 
        // GetById method above. It replies "201 Created" and puts that address in a "Location" header.
        // The address now really works, and it stays correct if we ever change the route.
        return CreatedAtAction(nameof(GetById), new { id = pothole.Id }, response);
    }

    // Fetch pothole by its ID
    /*
     * "{id:guid}" is a route parameter. Whatever sit in that part of the address is passed
     * into the method as "id". ":guid" is a constraint: this route only matches when the text
     * really is a GUID. That also keeps it from clashing with /v1/potholes/nearby, because
     * the word "nearby" is not a GUID.
     */
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PotholeResponse>> GetById(Guid id)
    {
        // FindAsync looks a row up by its primary key (our Id column).
        // It returns null when there is no such row.
        var pothole = await _db.Potholes.FindAsync(id);

        // No such pothole: reply "404 Not Found".
        if (pothole is null)
        {
            return NotFound();
        }

        // Found it: reply "200 OK" with the pothole as a PotholeResponse.
        return Ok(PotholeResponse.FromEntity(pothole));
    }

    // Driver confirms its still there.

    //POST /v1/potholes/{id}/confirm. There is no request body: the id in the address
    // says which pothole, and the word "confirm" says what the driver is doing.
    [HttpPost("{id:guid}/confirm")]
    public async Task<ActionResult<PotholeResponse>> Confirm(Guid id)
    {
        // Look the pothole up by its primary key. EF now TRACKS this object:
        // it remembers the original values, so it can tell what we change.
        var pothole = await _db.Potholes.FindAsync(id);

        // No such pothole: reply "404 Not Found"
        if (pothole is null)
        {
            return NotFound();
        }

        /*
         * An expired pothole can't be confirmed. Reply "409 Conflict" (the request clashes with
         * the pothole's current state) with a short explaination. A driver who still sees it can report it again as a new pothole.
         */
        if (pothole.Status == PotholeStatus.Expired)
        {
            return Problem(
                title: "Pothole has expired",
                detail: "This pothole has expired and can no longer be confirmed. Report it again if it is still there.",
                statusCode: StatusCodes.Status409Conflict
                );
        }

        // Count the confirmation and record when it happend (UTC).
        pothole.ConfirmCount += 1;
        pothole.LastConfirmedAt = DateTime.UtcNow;

        // Promote it: if it is still only Reported and has enough confirmations, it becomes Confirmed.
        if (pothole.Status == PotholeStatus.Reported && pothole.ConfirmCount >= ConfirmationsNeeded)
        {
            pothole.Status = PotholeStatus.Confirmed;
        }

        // Save. Because EF was tracking the object, it works out whci columns changed
        // and writes an UPDATE for just those (ConfirmCount, LastConfirmedAt, maybe Status)
        await _db.SaveChangesAsync();

        // Reply "200 Ok" with the updated pothole.
        return Ok(PotholeResponse.FromEntity(pothole));
    }

    // A driver says a pothole is gone.
    // POST /v1/potholes/{id}/dismiss. Like confirm, there is no body: the address says
    // which pothole and what the driver is saying.
    [HttpPost("{id:guid}/dismiss")]
    public async Task<ActionResult<PotholeResponse>> Dismiss(Guid id)
    {
        // Look the pothole up: EF tracks it so it can detect our changes
        var pothole = await _db.Potholes.FindAsync(id);

        // No such pothole: "404 Not Found".
        if (pothole is null)
        {
            return NotFound();
        }

        // Already expired: there is nothing left to dismiss, so reply "409 Conflict".
        if (pothole.Status == PotholeStatus.Expired)
        {
            return Problem(
                title: "Pothole has already expired",
                detail: "This pothole has already been marked as gone.",
                statusCode: StatusCodes.Status409Conflict);
        }

        // Count the dismissal.
        pothole.DismissCount += 1;

        // Expire it when BOTH are true:
        //  1. it has at least DismissalsToExpire dismissals, and
        //  2. dismissals outnumber confirmations (majority wins).
        if (pothole.DismissCount >= DismissalsToExpire && pothole.DismissCount > pothole.ConfirmCount)
        {
            pothole.Status = PotholeStatus.Expired;
        }

        // Save the changes (an UPDATE of DismissCount and maybe Status).
        await _db.SaveChangesAsync();

        // Reply "200 OK" with the updated pothole.
        return Ok(PotholeResponse.FromEntity(pothole));
    }


    /*
     * [HttpGet("nearby")] answers GET requests to /v1/potholes/nearby.
     * [FromQuery] says "fill the query object from the address (?latitude=...&longitude=...)".
     * It it required here because, with [ApiController], complex objects are read from the  request
     * body by default, and a GET request has no body.
     * The return type is a list of potholeResponse (possibly an empty list).
     */
    [HttpGet("nearby")]
    public async Task<ActionResult<List<PotholeResponse>>> GetNearby([FromQuery] NearbyPotholesQuery query)
    {
        // The driver's position as a map point. Longitude first again ( X = longitude, Y = latitude).
        var driverPosition = GeometryFactory.CreatePoint(new Coordinate(query.Longitude, query.Latitude));

        // CHANGED: we now build the query in stages. Nothing runs against the database until
        // ToListAsync() at the bottom, so we can add the heading filter only when it's needed.
        var potholesQuery = _db.Potholes

            // Skip potholes that have expired (assumed repaired or gone).
            .Where(p => p.Status != PotholeStatus.Expired)

            /*
             * Keep only potholes within th search radius. Entity Framework turns Distance(...)
             * into SQL Server's STDistance. For a geography column the result is in METRES,
             * which is why RadiusMeters can be compared to it directly.
             * IMPORTANT: this only gives metres because SQL Server calculates it. Don't move this
             * step into C# memory, where the same call would give an answer in degrees.
             */
            .Where(p => p.Location.Distance(driverPosition) <= query.RadiusMeters);

            // NEW: only filter by direction if the app told us which way the driver is heading.
            if (query.HeadingDegrees.HasValue)
            {
                // Copy into a plain local variable so the database query can use it as a simple value.
                var heading = query.HeadingDegrees.Value;

                potholesQuery = potholesQuery.Where(p =>

                    // A pothole with no recorded heading is always included (we can't tell its direction)...
                    // ...or its heading differs from the driver's by at most the tolerance...
                    // ...or the difference is almost a full circle. This handles the wrap-around:
                    // 350 and 10 differ by 340 on paper, but they are only 20 degrees apart in reality.
                    p.HeadingDegrees == null || Math.Abs(p.HeadingDegrees.Value - heading) <= HeadingToleranceDegrees || Math.Abs(p.HeadingDegrees.Value - heading) >= 360 - HeadingToleranceDegrees);
            }

            // Now add the ordering and the cap, and run the query.
            var potholes = await potholesQuery
                .OrderBy(p => p.Location.Distance(driverPosition))   // nearest first
                .Take(MaxNearbyResults)                              // never more than 50 rows
                .ToListAsync();                                      // run it now

            // Convert to the response shape and reply "200 OK".
            return Ok(potholes.Select(PotholeResponse.FromEntity).ToList());

    }
       




}