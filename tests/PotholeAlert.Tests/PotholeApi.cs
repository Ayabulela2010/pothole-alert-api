using System;
using System.Collections.Generic;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace PotholeAlert.Tests;

// A pothole as an outside app sees it in the JSON response.
public record PotholeView(
    Guid Id,
    double Latitude,
    double Longitude,
    double? HeadingDegrees,
    string Status,
    int ConfirmCount,
    int DismissCount);

// Helper methods for talking to the API in tests. Because each method starts with "this HttpClient client",
// it is an "extension method": we can write client.ReportAsync(...) as if HttpClient had it built in.
public static class PotholeApi
{
    // A real spot in Johannesburg that tests build on.
    public const double Lat = -26.2041;
    public const double Lon = 28.0473;

    // Sends a report and returns the raw response (for tests that check status codes).
    public static Task<HttpResponseMessage> ReportAsync(
        this HttpClient client, double latitude, double longitude, double? heading = null)
    {
        return client.PostAsJsonAsync("/v1/potholes", new { latitude, longitude, headingDegrees = heading });
    }

    // Sends a report, insists it succeeded, and returns the pothole from the response.
    public static async Task<PotholeView> ReportAndReadAsync(
        this HttpClient client, double latitude, double longitude, double? heading = null)
    {
        var response = await client.ReportAsync(latitude, longitude, heading);
        response.EnsureSuccessStatusCode();   // throws (failing the test) for any non-2xx status
        return (await response.Content.ReadFromJsonAsync<PotholeView>())!;
    }

    // Fetches one pothole by id and insists it exists.
    public static async Task<PotholeView> GetPotholeAsync(this HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"/v1/potholes/{id}");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PotholeView>())!;
    }

    public static Task<HttpResponseMessage> ConfirmAsync(this HttpClient client, Guid id)
    {
        return client.PostAsync($"/v1/potholes/{id}/confirm", content: null);   // these calls have no body
    }

    public static Task<HttpResponseMessage> DismissAsync(this HttpClient client, Guid id)
    {
        return client.PostAsync($"/v1/potholes/{id}/dismiss", content: null);
    }

    // Asks for potholes near a point and returns them in the order the API gave them.
    public static async Task<List<PotholeView>> NearbyAsync(
        this HttpClient client, double latitude, double longitude, int? radiusMeters = null, double? headingDegrees = null)
    {
        // FormattableString.Invariant forces "." as the decimal separator. Without it, a computer set to
        // South African regional settings would write -26,2041 (comma) and the URL would break.
        var query = FormattableString.Invariant($"?latitude={latitude}&longitude={longitude}");
        if (radiusMeters is not null)
        {
            query += FormattableString.Invariant($"&radiusMeters={radiusMeters}");
        }
        if (headingDegrees is not null)
        {
            query += FormattableString.Invariant($"&headingDegrees={headingDegrees}");
        }

        var response = await client.GetAsync("/v1/potholes/nearby" + query);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<PotholeView>>())!;
    }
}