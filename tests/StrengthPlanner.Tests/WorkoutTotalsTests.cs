using StrengthPlanner.Domain.Algorithms;

namespace StrengthPlanner.Tests;

/// <summary>Zbir treninga za rezime: serije, tonaža i trajanje od prve do poslednje serije.</summary>
public class WorkoutTotalsTests
{
    private static readonly DateTime Start = new(2026, 12, 23, 18, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Of_SumsLoadTimesReps_AndSpansFirstToLastSet_InAnyOrder()
    {
        var totals = WorkoutTotals.Of(
        [
            new TimedSet(80m, 8, Start.AddMinutes(52)),
            new TimedSet(100m, 5, Start),
            new TimedSet(82.5m, 10, Start.AddMinutes(20))
        ]);

        Assert.Equal(3, totals.SetCount);
        Assert.Equal(1965m, totals.TonnageKg);
        Assert.Equal(52, totals.DurationMinutes);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(20, null)]
    [InlineData(30, 1)]
    [InlineData(300 * 60, 300)]
    [InlineData(301 * 60, null)]
    [InlineData(26 * 3600, null)]
    public void Of_ReportsADuration_OnlyWhenTheSetsSayOne(int seconds, int? expectedMinutes)
    {
        var totals = WorkoutTotals.Of([new TimedSet(50m, 10, Start), new TimedSet(50m, 10, Start.AddSeconds(seconds))]);

        Assert.Equal(expectedMinutes, totals.DurationMinutes);
        Assert.Equal(1000m, totals.TonnageKg);
    }

    [Fact]
    public void Of_ASingleSet_HasNoDuration_AndNoSetsAreZero()
    {
        Assert.Null(WorkoutTotals.Of([new TimedSet(50m, 10, Start)]).DurationMinutes);
        Assert.Equal(new WorkoutTotals(0, 0m, null), WorkoutTotals.Of([]));
    }
}
