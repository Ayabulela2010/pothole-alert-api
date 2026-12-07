// NEW: we now create Pothole objects, so we need the Models namespace.
using PotholeAlert.Api.Models;

using PotholeAlert.Api.Rules;

namespace PotholeAlert.Tests;

public class PotholeRulesTests
{
    // ======================= HeadingsMatch (unchanged) =======================

    [Theory]
    [InlineData(90.0, 90.0)]    // identical headings
    [InlineData(90.0, 120.0)]   // 30 degrees apart
    [InlineData(90.0, 135.0)]   // exactly 45 apart: the boundary is allowed
    [InlineData(135.0, 90.0)]   // same pair in the other order
    [InlineData(350.0, 10.0)]   // 340 apart on paper, only 20 across the wrap-around
    [InlineData(10.0, 350.0)]   // the wrap-around pair in the other order
    [InlineData(0.0, 360.0)]    // 0 and 360 are the same direction (north)
    [InlineData(0.0, 315.0)]    // exactly 45 apart across the wrap-around: allowed
    public void HeadingsMatch_ReturnsTrue_WhenHeadingsAreCloseTogether(double first, double second)
    {
        var result = PotholeRules.HeadingsMatch(first, second);
        Assert.True(result);
    }

    [Theory]
    [InlineData(90.0, 270.0)]   // opposite directions (oncoming traffic)
    [InlineData(0.0, 180.0)]    // opposite again
    [InlineData(90.0, 180.0)]   // 90 apart (a cross street)
    [InlineData(90.0, 136.0)]   // just over the 45 limit
    [InlineData(0.0, 314.0)]    // just over the limit across the wrap-around
    [InlineData(350.0, 100.0)]  // 110 apart across the wrap-around
    public void HeadingsMatch_ReturnsFalse_WhenHeadingsDifferTooMuch(double first, double second)
    {
        var result = PotholeRules.HeadingsMatch(first, second);
        Assert.False(result);
    }

    [Fact]
    public void HeadingsMatch_ReturnsTrue_WhenEitherHeadingIsUnknown()
    {
        Assert.True(PotholeRules.HeadingsMatch(null, 90.0));
        Assert.True(PotholeRules.HeadingsMatch(90.0, null));
        Assert.True(PotholeRules.HeadingsMatch(null, null));
    }

    // ======================= NEW: a helper for building test potholes =======================

    // Builds a Pothole with just the fields the rules care about.
    // Parameters with "= value" are optional: a test only mentions the ones it wants to change.
    // We don't set Location, because the rules never look at it.
    private static Pothole MakePothole(
        PotholeStatus status = PotholeStatus.Reported,
        int confirmCount = 0,
        int dismissCount = 0)
    {
        return new Pothole
        {
            Status = status,
            ConfirmCount = confirmCount,
            DismissCount = dismissCount
        };
    }

    // ======================= NEW: ApplyConfirmation =======================

    [Fact]
    public void ApplyConfirmation_IncrementsCountAndRecordsTime()
    {
        // Arrange: a fresh pothole and a FIXED time. Passing the time in is exactly why
        // ApplyConfirmation takes it as a parameter: we can check the exact value.
        var pothole = MakePothole(confirmCount: 2);
        var now = new DateTime(2026, 12, 7, 9, 0, 0, DateTimeKind.Utc);

        // Act
        PotholeRules.ApplyConfirmation(pothole, now);

        // Assert: Assert.Equal(expected, actual)
        Assert.Equal(3, pothole.ConfirmCount);
        Assert.Equal(now, pothole.LastConfirmedAt);
    }

    [Fact]
    public void ApplyConfirmation_PromotesReportedToConfirmed()
    {
        var pothole = MakePothole(status: PotholeStatus.Reported);

        PotholeRules.ApplyConfirmation(pothole, DateTime.UtcNow);

        Assert.Equal(PotholeStatus.Confirmed, pothole.Status);
    }

    [Fact]
    public void ApplyConfirmation_KeepsConfirmedPotholeConfirmed()
    {
        var pothole = MakePothole(status: PotholeStatus.Confirmed, confirmCount: 1);

        PotholeRules.ApplyConfirmation(pothole, DateTime.UtcNow);

        Assert.Equal(PotholeStatus.Confirmed, pothole.Status);
    }

    [Fact]
    public void ApplyConfirmation_DoesNotReviveAnExpiredPothole()
    {
        // The controller refuses to confirm an expired pothole (409). This test records that,
        // even if the rule were called directly, only a Reported pothole is ever promoted.
        var pothole = MakePothole(status: PotholeStatus.Expired);

        PotholeRules.ApplyConfirmation(pothole, DateTime.UtcNow);

        Assert.Equal(PotholeStatus.Expired, pothole.Status);
    }

    // ======================= NEW: ApplyDismissal =======================

    [Fact]
    public void ApplyDismissal_IncrementsDismissCountByOne()
    {
        var pothole = MakePothole(dismissCount: 4);

        PotholeRules.ApplyDismissal(pothole);

        Assert.Equal(5, pothole.DismissCount);
    }

    // A table of cases. Each row gives: the starting status, the confirmations the pothole already has,
    // the dismissals it already has BEFORE this dismissal, and the status we expect AFTER it.
    // The rule: expire when dismissals (after adding this one) are at least 2 AND more than the confirmations.
    [Theory]
    [InlineData(PotholeStatus.Reported, 0, 0, PotholeStatus.Reported)]   // 1 dismissal: below the minimum of 2
    [InlineData(PotholeStatus.Reported, 0, 1, PotholeStatus.Expired)]    // 2 dismissals, 2 > 0 confirmations
    [InlineData(PotholeStatus.Confirmed, 1, 0, PotholeStatus.Confirmed)]  // 1 dismissal: below the minimum of 2
    [InlineData(PotholeStatus.Confirmed, 1, 1, PotholeStatus.Expired)]    // 2 dismissals, 2 > 1 confirmation
    [InlineData(PotholeStatus.Confirmed, 2, 1, PotholeStatus.Confirmed)]  // 2 dismissals, but 2 is NOT more than 2 confirmations
    [InlineData(PotholeStatus.Confirmed, 2, 2, PotholeStatus.Expired)]    // 3 dismissals, 3 > 2 confirmations
    [InlineData(PotholeStatus.Confirmed, 3, 2, PotholeStatus.Confirmed)]  // 3 dismissals, but 3 is NOT more than 3 confirmations
    [InlineData(PotholeStatus.Confirmed, 3, 3, PotholeStatus.Expired)]    // 4 dismissals, 4 > 3 confirmations
    public void ApplyDismissal_SetsTheExpectedStatus(
        PotholeStatus startingStatus,
        int confirmCount,
        int dismissCountBefore,
        PotholeStatus expectedStatus)
    {
        var pothole = MakePothole(startingStatus, confirmCount, dismissCountBefore);

        PotholeRules.ApplyDismissal(pothole);

        Assert.Equal(expectedStatus, pothole.Status);
    }
}