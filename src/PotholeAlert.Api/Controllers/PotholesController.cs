using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using PotholeAlert.Api.Data;
using PotholeAlert.Api.Dtos;
using PotholeAlert.Api.Models;

// CHANGED: gives us PotholeRules.
using PotholeAlert.Api.Rules;

namespace PotholeAlert.Api.Controllers;

[ApiController]
[Route("v1/potholes")]
public class PotholesController : ControllerBase
{
    // GPS coordinate system 4326 (WGS 84); this factory labels our map points with it.
    private static readonly GeometryFactory GeometryFactory = new GeometryFactory(new PrecisionModel(), 4326);

    // The most potholes one "nearby" request may return. This limits what the API sends back,
    // so it stays here; the pothole rules live in PotholeRules.
    private const int MaxNearbyResults = 50;

    private readonly PotholeDbContext _db;

    public PotholesController(PotholeDbContext db)
    {
        _db = db;
    }

    // ---------------- Report a pothole (merges duplicates) ----------------
    [HttpPost]
    public async Task<ActionResult<PotholeResponse>> Create(CreatePotholeRequest request)
    {
        var now = DateTime.UtcNow;

        // The reported position as a map point (X = longitude, Y = latitude).
        var location = GeometryFactory.CreatePoint(new Coordinate(request.Longitude, request.Latitude));

        // Find existing, non-expired potholes within the merge radius, nearest first.
        // CHANGED: the radius now comes from PotholeRules.
        var candidates = await _db.Potholes
            .Where(p => p.Status != PotholeStatus.Expired)
            .Where(p => p.Location.Distance(location) <= PotholeRules.MergeRadiusMeters)
            .OrderBy(p => p.Location.Distance(location))
            .ToListAsync();

        // Take the nearest candidate whose heading is compatible.
        // CHANGED: the heading comparison is now PotholeRules.HeadingsMatch.
        var existing = candidates.FirstOrDefault(p => PotholeRules.HeadingsMatch(p.HeadingDegrees, request.HeadingDegrees));

        if (existing is not null)
        {
            // CHANGED: count it as a confirmation using the shared rule (and the time we captured above).
            PotholeRules.ApplyConfirmation(existing, now);

            // If the existing pothole had no heading but this report has one, keep it.
            existing.HeadingDegrees ??= request.HeadingDegrees;

            await _db.SaveChangesAsync();

            // "200 OK" (not 201): nothing new was created.
            return Ok(PotholeResponse.FromEntity(existing));
        }

        // No match: create a brand-new pothole.
        var pothole = new Pothole
        {
            Location = location,
            HeadingDegrees = request.HeadingDegrees,
            Status = PotholeStatus.Reported,
            ConfirmCount = 0,
            CreatedAt = now,
            LastConfirmedAt = now
        };

        _db.Potholes.Add(pothole);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = pothole.Id }, PotholeResponse.FromEntity(pothole));
    }

    // ---------------- Fetch one pothole by its id ----------------
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PotholeResponse>> GetById(Guid id)
    {
        var pothole = await _db.Potholes.FindAsync(id);

        if (pothole is null)
        {
            return NotFound();
        }

        return Ok(PotholeResponse.FromEntity(pothole));
    }

    // ---------------- A driver confirms "it is still there" ----------------
    [HttpPost("{id:guid}/confirm")]
    public async Task<ActionResult<PotholeResponse>> Confirm(Guid id)
    {
        var pothole = await _db.Potholes.FindAsync(id);

        if (pothole is null)
        {
            return NotFound();
        }

        // An expired pothole can't be confirmed: "409 Conflict".
        if (pothole.Status == PotholeStatus.Expired)
        {
            return Problem(
                title: "Pothole has expired",
                detail: "This pothole has expired and can no longer be confirmed. Report it again if it is still there.",
                statusCode: StatusCodes.Status409Conflict);
        }

        // CHANGED: apply the shared rule, passing the current time.
        PotholeRules.ApplyConfirmation(pothole, DateTime.UtcNow);

        await _db.SaveChangesAsync();
        return Ok(PotholeResponse.FromEntity(pothole));
    }

    // ---------------- A driver says "it is gone" ----------------
    [HttpPost("{id:guid}/dismiss")]
    public async Task<ActionResult<PotholeResponse>> Dismiss(Guid id)
    {
        var pothole = await _db.Potholes.FindAsync(id);

        if (pothole is null)
        {
            return NotFound();
        }

        if (pothole.Status == PotholeStatus.Expired)
        {
            return Problem(
                title: "Pothole has already expired",
                detail: "This pothole has already been marked as gone.",
                statusCode: StatusCodes.Status409Conflict);
        }

        // CHANGED: the count-and-maybe-expire logic is now one call to the shared rule.
        PotholeRules.ApplyDismissal(pothole);

        await _db.SaveChangesAsync();
        return Ok(PotholeResponse.FromEntity(pothole));
    }

    // ---------------- Find potholes near a position ----------------
    [HttpGet("nearby")]
    public async Task<ActionResult<List<PotholeResponse>>> GetNearby([FromQuery] NearbyPotholesQuery query)
    {
        var driverPosition = GeometryFactory.CreatePoint(new Coordinate(query.Longitude, query.Latitude));

        var potholesQuery = _db.Potholes
            .Where(p => p.Status != PotholeStatus.Expired)
            .Where(p => p.Location.Distance(driverPosition) <= query.RadiusMeters);

        // Only filter by direction if the app told us which way the driver is heading.
        if (query.HeadingDegrees.HasValue)
        {
            var heading = query.HeadingDegrees.Value;

            // CHANGED: the tolerance now comes from PotholeRules. This filter must stay written out here
            // (not call HeadingsMatch) because it has to be translated into SQL, and SQL Server
            // can't run our C# method.
            potholesQuery = potholesQuery.Where(p =>
                p.HeadingDegrees == null
                || Math.Abs(p.HeadingDegrees.Value - heading) <= PotholeRules.HeadingToleranceDegrees
                || Math.Abs(p.HeadingDegrees.Value - heading) >= 360 - PotholeRules.HeadingToleranceDegrees);
        }

        var potholes = await potholesQuery
            .OrderBy(p => p.Location.Distance(driverPosition))
            .Take(MaxNearbyResults)
            .ToListAsync();

        return Ok(potholes.Select(PotholeResponse.FromEntity).ToList());
    }
}