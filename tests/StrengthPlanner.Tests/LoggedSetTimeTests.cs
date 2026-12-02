using StrengthPlanner.Domain.Algorithms;

namespace StrengthPlanner.Tests;

public class LoggedSetTimeTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 18, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-3600)]
    [InlineData(int.MinValue)]
    public void NoAge_OrANegativeOne_IsNow(int? ageSeconds) =>
        Assert.Equal(Now, LoggedSetTime.PerformedAt(Now, ageSeconds));

    [Fact]
    public void AnAge_PlacesTheSetThatLongAgo() =>
        Assert.Equal(Now.AddHours(-3), LoggedSetTime.PerformedAt(Now, 3 * 3600));

    [Theory]
    [InlineData(30 * 24 * 3600)]
    [InlineData(30 * 24 * 3600 + 1)]
    [InlineData(int.MaxValue)]
    public void AnAgeBeyondTheLimit_CountsAsTheLimit(int ageSeconds) =>
        Assert.Equal(Now - TrainingConstants.MaxLoggedSetAge, LoggedSetTime.PerformedAt(Now, ageSeconds));
}
