using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using PotholeAlert.Api.Data;
using PotholeAlert.Api.Dtos;
using PotholeAlert.Api.Models;

namespace PotholeAlert.Api.Controllers;

[ApiController]
[Route("v1/potholes")]
public class PotholesController : ControllerBase
{
    // GPS coordinate system 4326 (WGS 84); this factory labels our map points with it.
    private static readonly GeometryFactory GeometryFactory = new GeometryFactory(new PrecisionModel(), 4326);

    // The most potholes one "nearby" request may return.
    private const int MaxNearbyResults = 50;

    // How far (degrees) two headings may differ and still count as "the same direction".
    private const double HeadingToleranceDegrees = 45.0;

    // Confirmations (beyond the reporter) needed to change a pothole from Reported to Confirmed.
    private const int ConfirmationsNeeded = 1;

    // Minimum dismissals before a pothole can expire (it must also have more dismissals than confirmations).
    private const int DismissalsToExpire = 2;

    // NEW: a new report within this many metres of an existing pothole (and heading the same
    // way) is treated as the same pothole, not a new one.
    private const double MergeRadiusMeters = 15.0;

    private readonly PotholeDbContext _db;

    public PotholesController(PotholeDbContext db)
    {
        _db = db;
    }

    // ---------------- Report a pothole (CHANGED: now merges duplicates) ----------------
    [HttpPost]
    public async Task<ActionResult<PotholeResponse>> Create(CreatePotholeRequest request)
    {
        var now = DateTime.UtcNow;

        // The reported position as a map point (X = longitude, Y = latitude).
        var location = GeometryFactory.CreatePoint(new Coordinate(request.Longitude, request.Latitude));

        // NEW: find existing, non-expired potholes within the merge radius, nearest first.
        // SQL Server does the distance calculation (in metres) and uses the spatial index.
        var candidates = await _db.Potholes
            .Where(p => p.Status != PotholeStatus.Expired)
            .Where(p => p.Location.Distance(location) <= MergeRadiusMeters)
            .OrderBy(p => p.Location.Distance(location))
            .ToListAsync();

        // NEW: from those candidates, take the nearest one whose heading is compatible.
        // This check runs in C# (not SQL) because the list is tiny. FirstOrDefault gives null if none match.
        var existing = candidates.FirstOrDefault(p => HeadingsMatch(p.HeadingDegrees, request.HeadingDegrees));

        // NEW: a match means this report is another sighting of a pothole we already know.
        if (existing is not null)
        {
            // Count it as a confirmation (also refreshes LastConfirmedAt and may promote it to Confirmed).
            ApplyConfirmation(existing);

            // If the existing pothole had no heading but this report has one, keep it.
            // "??=" means "assign only if the left side is currently null".
            existing.HeadingDegrees ??= request.HeadingDegrees;

            await _db.SaveChangesAsync();

            // "200 OK" (not 201): nothing new was created; we return the pothole it merged into.
            return Ok(PotholeResponse.FromEntity(existing));
        }

        // No match: create a brand-new pothole, exactly as before.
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

    // ---------------- A driver confirms "it is still there" (CHANGED: uses ApplyConfirmation) ----------------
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

        // CHANGED: the add-1 / update-time / promote logic now lives in one helper (below).
        ApplyConfirmation(pothole);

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

        pothole.DismissCount += 1;

        // Expire it when it has enough dismissals AND dismissals outnumber confirmations.
        if (pothole.DismissCount >= DismissalsToExpire && pothole.DismissCount > pothole.ConfirmCount)
        {
            pothole.Status = PotholeStatus.Expired;
        }

        await _db.SaveChangesAsync();
        return Ok(PotholeResponse.FromEntity(pothole));
    }

    // ---------------- Find potholes near a position (unchanged) ----------------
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

            potholesQuery = potholesQuery.Where(p =>
                p.HeadingDegrees == null
                || Math.Abs(p.HeadingDegrees.Value - heading) <= HeadingToleranceDegrees
                || Math.Abs(p.HeadingDegrees.Value - heading) >= 360 - HeadingToleranceDegrees);
        }

        var potholes = await potholesQuery
            .OrderBy(p => p.Location.Distance(driverPosition))
            .Take(MaxNearbyResults)
            .ToListAsync();

        return Ok(potholes.Select(PotholeResponse.FromEntity).ToList());
    }

    // ---------------- NEW: helper methods used by the endpoints above ----------------

    // Records one more confirmation on a pothole (it does NOT save to the database).
    // "private static" = only usable inside this class, and it needs no controller instance.
    private static void ApplyConfirmation(Pothole pothole)
    {
        // Count it and record when it happened (UTC).
        pothole.ConfirmCount += 1;
        pothole.LastConfirmedAt = DateTime.UtcNow;

        // Promote it from Reported to Confirmed once it has enough confirmations.
        if (pothole.Status == PotholeStatus.Reported && pothole.ConfirmCount >= ConfirmationsNeeded)
        {
            pothole.Status = PotholeStatus.Confirmed;
        }
    }

    // True when two headings point roughly the same way. A missing heading (null) matches anything,
    // because with no direction recorded we can't say they differ.
    private static bool HeadingsMatch(double? first, double? second)
    {
        if (first is null || second is null)
        {
            return true;
        }

        // The size of the gap between the headings.
        var difference = Math.Abs(first.Value - second.Value);

        // Close on the dial, or close across the wrap-around (350 and 10 are only 20 apart).
        return difference <= HeadingToleranceDegrees || difference >= 360 - HeadingToleranceDegrees;
    }
}