// Provides the [Range] attribite for declaring allowed values.
using System.ComponentModel.DataAnnotations;

// Provides [BindRequired], which makes a value in the address mandatory (explained bewlow)
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace PotholeAlert.Api.Dtos;

/*
 * The inputs for "which potholes are near me?" (GET /v1/potholes/nearby).
 * The app sends them in the address, for example:
 *  /v1/potholes/nearby?latitude=-26.2041&longitude=28.0473&headingDegrees=90&radiusMeters=300
 */
public class NearbyPotholesQuery
{
    /*
     * The driver's current position: latitude from -90 to 90 (Johannesburg is about -26.2).
     * [BindRequired] means the address MUST contain this value. Without it, a missing latitude
     * would silently become 0 (a point in the ocean) and return wrong results.
     * The [Range] uses decimal limits (".0") for the same reason as in the request class.
     */
    [BindRequired]
    [Range(-90.0, 90.0)]
    public double Latitude { get; set; }

    // The driver's current position: longitude from -180 to 180 (Johannesburg is about 28.0).
    [BindRequired]
    [Range(-180, 180)]
    public double Longitude { get; set; }

    /*
     * Optional: the direction the driver is travelling, in degrees (0 = north, 90 = east, 180 = south, 270 =west).
     * Later we will use it to hide potholes on the opposite side of the road.
     * "double?" means a number or nothing, so apps may leave it out.
     */
    [Range(0.0, 360.0)]
    public double? HeadingDegrees { get; set; }

    /*
     * How far around the driver to search, in metres. If the app doesn't say, we use 500.
     * The limits (10 to 5000) protect the server: nobody can ask for a search that covers a whole
     * city. Whole-number limits are fine here because RadiusMeters is a whole number.
     */
    [Range(10, 5000)]
    public int RadiusMeters { get; set; } = 500;
}