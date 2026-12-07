// Provides [JsonConverter] and JsonStringEnumConverter, used below to send the status as text.
using System.Text.Json.Serialization;

// Gives us the Pothole entity and PotholeStatus enum from the Models folder.
using PotholeAlert.Api.Models;

namespace PotholeAlert.Api.Dtos;

/*
 * The data the API sends back to an app when it describes a pothole.
 * Example of the JSON an app would receive:
 *  {"id": "...", "latitude": -26.2041, "longitude": 28.0473, "headingDegrees": 90,
 *  "status": "Reported", "confirmCount": 0, "createdAt": "2026-12-02T11:55:00Z", "lastConfirmedAt": "2026-12-02T11:55:00Z"}
 */
public class PotholeResponse
{
    // The unique id of the pothole. apps use it later to confirm or dismiss this pothole.
    public Guid Id { get; set; }

    // Latitude and longitude as plain numbers, the same names the request class uses.
    public double Latitude { get; set; }
    public double Longitude { get; set; }

    // The direction of travel when it was reported (0-360), or null if the app didn't send one.
    public double? HeadingDegrees { get; set; }

    /*
     * Where the pothole is in its lifecycle: Reported, Confirmed or Expired.
     * by default, JSON would show an enum as a number (0, 1, 2).
     * This attribute makes it show the readable name instead ("Confirmed").
     */
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PotholeStatus Status { get; set; }

    // How many drivers have confirmed it is still there.
    public int ConfirmCount { get; set; }

    // How many drivers have said it is gone.
    public int DismissCount { get; set; }

    // When it was first reported, and when it was last confirmed both UTC.
    public DateTime CreatedAt { get; set; }
    public DateTime LastConfirmedAt { get; set; }

    /*
     * Builds a response from a database Pothole.
     * "static" means this method belongs to the class itself, not to one object,
     * so we call it as PotholeResponse.FromEntity(pothole) without creating  response first.
     */
    public static PotholeResponse FromEntity(Pothole pothole)
    {
        // "new PotholeResponse {...}" creates a response and fills in its properties in one go.
        return new PotholeResponse
        {
            Id = pothole.Id,

            // Un-pack the Point. On a Point, Y is latitude and X is longitude.
            Latitude = pothole.Location.Y,
            Longitude = pothole.Location.X,

            // The remaining fields copy across unchanged.
            HeadingDegrees = pothole.HeadingDegrees,
            Status = pothole.Status,
            ConfirmCount = pothole.ConfirmCount,
            DismissCount = pothole.DismissCount,
            CreatedAt = pothole.CreatedAt,
            LastConfirmedAt = pothole.LastConfirmedAt
        };
    }
}