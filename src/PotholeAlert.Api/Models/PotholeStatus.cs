namespace PotholeAlert.Api.Models
{
    public enum  PotholeStatus
    {
        Reported, // Driver reported but no one else has confirmed yet.
        Confirmed,
        Expired // Pothole has not been confirmed for a long time or was dismissed.
    }
}