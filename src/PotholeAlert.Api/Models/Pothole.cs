using NetTopologySuite.Geometries;
namespace PotholeAlert.Api.Models;

public class Pothole
{
    /*
     * The unique identifier for this pothole.
     * Guid is a 128-bit unique value, for example 3f2504e0-4f89-11d3-9a0c-0305e82c3301.
     * We will tell Entity Framework to generate it automatically when a new pothole is created.
     */
    public Guid Id { get; set; }

    /*
     * The location of the pothole, as a single GPS point.
     * Stored in SQL Server as a geography column, which understands the curved Earth
     * and allows queries like "everything within 300 metres of this point".
     * Remember: on a point, X is LONGITUDE and Y is LATITUDE. That is the reverse of how
     * we normally think of coordinates, but it is the standard for GIS systems.
     */
    public Point Location { get; set; } = null!;

    /*
     * The direction the driver was travelling when they reported the pothole, in degrees:
     * 0 = north, 90 = east, 180 = south, 270 = west. This is used to filter out potholes that are on the other side of the road. 
     */
    public double? HeadingDegrees { get; set; }

    // Where the pothole is in its lifecycle: Reported, Confirmed, or Expired.
    // New potholes start as Reported.
    public PotholeStatus Status { get; set; } = PotholeStatus.Reported;

    // How many drivers have said "it is still there", A whole number starting from 0;
    public int ConfirmCount { get; set; }

    // How many drivers gave said "it is gone". A whole number, starting at 0.
    // Later, when enough drivers dismiss a pothole, it will be marked Expired
    // (that logic is written later)
    public int DismissCount { get; set; }

    // When the first report arrives. We will always store UTC, a single worldwide time standard, so South African time zones don't cause confusion
    public DateTime CreatedAt { get; set; }

    // The last time a driver confirmed the pothole (UTC).
    // Will use later to expire potholes no one has confirmed for a long time.
    public DateTime LastConfirmedAt { get; set; }

}
