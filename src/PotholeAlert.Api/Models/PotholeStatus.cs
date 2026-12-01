namespace PotholeAlert.Api.Models
{
    public enum  PotholeStatus
    {
        Reported, // Driver reported but no one else has confirmed yet.
        Confirmed, // At least one other driver has confirmed it is really there. Only potholes in this state will appear on "newby potholes"
        Expired // Pothole has not been confirmed for a long time or was dismissed.
    }
}