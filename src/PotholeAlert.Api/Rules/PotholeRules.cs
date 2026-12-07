// Gives us the Pothole entity and PotholeStatus enum.
using PotholeAlert.Api.Models;

namespace PotholeAlert.Api.Rules;

// All the business rules about potholes, in one place.
// "static class" means: you never create an object from it. You call its methods directly,
// like PotholeRules.HeadingsMatch(...). It holds no data of its own.
// Nothing in here touches the database or the web server, so it is easy to test.
public static class PotholeRules
{
    // "public const" = a fixed value that never changes while the program runs,
    // and that other files (including tests) can read.

    // How far (in degrees) two headings may differ and still count as "the same direction".
    public const double HeadingToleranceDegrees = 45.0;

    // How many confirmations (beyond the reporter) change a pothole from Reported to Confirmed.
    public const int ConfirmationsNeeded = 1;

    // The minimum number of dismissals before a pothole can expire.
    // It must ALSO have more dismissals than confirmations.
    public const int DismissalsToExpire = 2;

    // A new report within this many metres of an existing pothole (heading the same way)
    // is treated as the same pothole.
    public const double MergeRadiusMeters = 15.0;

    // True when two headings point roughly the same way.
    // A missing heading (null) matches anything, because with no direction recorded
    // we can't say they differ.
    public static bool HeadingsMatch(double? first, double? second)
    {
        // "is null" checks for "no value". If either heading is unknown, treat them as matching.
        if (first is null || second is null)
        {
            return true;
        }

        // The size of the gap between the two headings, ignoring which is larger.
        var difference = Math.Abs(first.Value - second.Value);

        // Close on the compass dial, OR close across the wrap-around
        // (350 and 10 differ by 340 on paper but are only 20 degrees apart).
        return difference <= HeadingToleranceDegrees
            || difference >= 360 - HeadingToleranceDegrees;
    }

    // Records one more "still there" confirmation on a pothole.
    // It changes the object it is given; it does NOT save anything to the database.
    // "now" is passed in (instead of read from the clock inside) so a test can supply a fixed time.
    public static void ApplyConfirmation(Pothole pothole, DateTime now)
    {
        // Count it and record when it happened.
        pothole.ConfirmCount += 1;
        pothole.LastConfirmedAt = now;

        // Promote from Reported to Confirmed once it has enough confirmations.
        // A pothole that is already Confirmed stays Confirmed.
        if (pothole.Status == PotholeStatus.Reported && pothole.ConfirmCount >= ConfirmationsNeeded)
        {
            pothole.Status = PotholeStatus.Confirmed;
        }
    }

    // Records one more "it is gone" dismissal on a pothole.
    // Like ApplyConfirmation, it only changes the object; saving is done elsewhere.
    public static void ApplyDismissal(Pothole pothole)
    {
        pothole.DismissCount += 1;

        // Expire it when BOTH are true:
        //  1. it has at least DismissalsToExpire dismissals, and
        //  2. dismissals outnumber confirmations (a simple majority says "it's gone").
        if (pothole.DismissCount >= DismissalsToExpire && pothole.DismissCount > pothole.ConfirmCount)
        {
            pothole.Status = PotholeStatus.Expired;
        }
    }
}