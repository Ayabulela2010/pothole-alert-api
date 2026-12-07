// The rules we are testing.
using PotholeAlert.Api.Rules;

// Xunit provides [Fact], [Theory], [InlineData] and Assert. The test project already references it.
namespace PotholeAlert.Tests;

// A test class is a normal class. The test runner finds every method inside it that is marked
// with [Fact] or [Theory] and runs each one.
public class PotholeRulesTests
{
    // [Theory] = "run this same test several times with different inputs".
    // Each [InlineData(...)] line is one run: its values are passed in as first and second.
    // The runner counts each line as a separate test.
    // The name follows a common pattern: Method_ExpectedResult_Condition.
    [Theory]
    [InlineData(90.0, 90.0)]    // identical headings
    [InlineData(90.0, 120.0)]   // 30 degrees apart
    [InlineData(90.0, 135.0)]   // exactly 45 apart: the boundary is allowed
    [InlineData(135.0, 90.0)]   // same pair in the other order (order must not matter)
    [InlineData(350.0, 10.0)]   // 340 apart on paper, only 20 across the wrap-around
    [InlineData(10.0, 350.0)]   // the wrap-around pair in the other order
    [InlineData(0.0, 360.0)]    // 0 and 360 are the same direction (north)
    [InlineData(0.0, 315.0)]    // exactly 45 apart across the wrap-around: allowed
    public void HeadingsMatch_ReturnsTrue_WhenHeadingsAreCloseTogether(double first, double second)
    {
        // Arrange/Act/Assert is the usual shape of a test:
        // Act: call the code under test.
        var result = PotholeRules.HeadingsMatch(first, second);

        // Assert: check the answer. If this is false, the test FAILS and tells us which inputs did it.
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

        // This time the right answer is false.
        Assert.False(result);
    }

    // [Fact] = "run this test once, with no inputs".
    [Fact]
    public void HeadingsMatch_ReturnsTrue_WhenEitherHeadingIsUnknown()
    {
        // A missing heading (null) can't be said to differ, so it matches anything.
        Assert.True(PotholeRules.HeadingsMatch(null, 90.0));
        Assert.True(PotholeRules.HeadingsMatch(90.0, null));
        Assert.True(PotholeRules.HeadingsMatch(null, null));
    }
}