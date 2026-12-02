// Provides the [Range] attribute, which let's us declare the allowed values for a field.
using System.ComponentModel.DataAnnotations;

// Project name + folder name, the same convention as Models and Data.
namespace PotholeAlert.Api.Dtos;

/*
 * The data an app sends when it reports a pothole (POST /v1/potholes).
 * Example of the JSON an app would send:
 *  {"latitude": -26.2041, "longitude": 28.0473, "headingDegrees": 90}
 */
public class CreatePotholeRequest
{
    /*
     * How far north or south of the equator the pothole is, in degrees.
     * Valid values run from -90 (south pole) to 90 (north pole). Johannesburg is about -26.2.
     * "required" means the caller must include this field. If it is missing, the API
     * rejects the request, insted of quietly treating a missing latitude as 0.
     *  [Range(min, max)] rejects any value outside the limits (both limits are allowed)
     */
    [Range(-90.0, 90.0)]
    public required double Latitude { get; set; }

    /*
     * How far east or west of the Greenwich line the pothole is, in degrees.
     * Valid values run from -180 to 180. Johannesburg is about 28.0.
     */
    [Range(-180.0, 180.0)]
    public required double Longitude { get; set; }

    /*
     * Optional: the direction the driver was travelling, in degrees
     * (0 = north, 90 = east, 180 = south, 270 = west). 360 is accepted and means north.
     * "double?" means a number or nothing, so apps that don't know the direction can leave it out.
     */
    [Range(0.0, 360.0)]
    public double? HeadingDegrees { get; set; }
}