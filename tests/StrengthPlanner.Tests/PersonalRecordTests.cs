using StrengthPlanner.Domain.Algorithms;

namespace StrengthPlanner.Tests;

/// <summary>
/// Report G2: Seated Leg Curl 40 kg × 7 got a record badge although the same set was already on file.
/// Its estimate reads 49.333… kg and the record holds 49.33, so the raw estimate "beat" itself.
/// </summary>
public class PersonalRecordTests
{
    private readonly E1RmCalculator _calculator = new();

    [Fact]
    public void TheReportedSet_RepeatedAWeekLater_IsNotARecord()
    {
        var estimate = _calculator.EstimateOneRepMax(40m, 7);
        var stored = PersonalRecord.AsStored(estimate);

        Assert.Equal(49.33m, stored);
        Assert.True(estimate > stored, "the defect needs an estimate above its own stored value");
        Assert.False(PersonalRecord.IsNew(estimate, stored));
    }

    /// <summary>
    /// Every set an estimate can be read from, repeated against its own stored value. The old rule
    /// (raw estimate &gt; stored record) is kept as the oracle for how many it used to mark.
    /// </summary>
    [Fact]
    public void NoSet_RepeatedExactly_IsEverARecord()
    {
        var falseUnderOldRule = 0;
        var cases = 0;

        foreach (var (weight, reps, rir) in EstimableSets())
        {
            var estimate = _calculator.EstimateOneRepMax(weight, reps, rir);
            var stored = PersonalRecord.AsStored(estimate);
            cases++;

            if (estimate > stored)
            {
                falseUnderOldRule++;
            }

            Assert.False(
                PersonalRecord.IsNew(estimate, stored),
                $"{weight} kg × {reps} at RIR {rir} is a record against itself");
        }

        // The measurement the write-up quotes, taken here rather than remembered: the old rule marked
        // 1,656 of 5,760 (28.75%). Part of it is C# decimal rounding a repeating n/30 upward (60 kg x 5
        // reads 70.000...0002), not only a third left over; a Python port counted 1,700 and was wrong.
        Assert.Equal(5760, cases);
        Assert.Equal(1656, falseUnderOldRule);
    }

    [Fact]
    public void OneMoreRep_AtTheSameLoad_IsARecord()
    {
        var before = PersonalRecord.AsStored(_calculator.EstimateOneRepMax(40m, 7));
        var after = _calculator.EstimateOneRepMax(40m, 8);

        Assert.True(PersonalRecord.IsNew(after, before));
    }

    [Fact]
    public void TheSmallestStoredDifference_StillCounts()
    {
        Assert.True(PersonalRecord.IsNew(100.01m, 100.00m));
        Assert.False(PersonalRecord.IsNew(100.004m, 100.00m));
        Assert.True(PersonalRecord.IsNew(100.005m, 100.00m));
    }

    [Fact]
    public void TheFirstEstimate_IsNotARecord()
    {
        Assert.False(PersonalRecord.IsNew(120m, null));
    }

    [Theory]
    [InlineData(49.333, 49.33)]
    [InlineData(49.335, 49.34)]
    [InlineData(49.325, 49.33)]
    [InlineData(100, 100)]
    public void AnEstimate_IsStoredRoundedHalfAwayFromZero(double estimate, double stored)
    {
        Assert.Equal((decimal)stored, PersonalRecord.AsStored((decimal)estimate));
    }

    private static IEnumerable<(decimal Weight, int Reps, int Rir)> EstimableSets()
    {
        for (var weight = 2.5m; weight <= 300m; weight += 2.5m)
        {
            for (var reps = 1; reps <= TrainingConstants.EpleyRepCap; reps++)
            {
                for (var rir = 0; rir <= TrainingConstants.E1RmMaxRir; rir++)
                {
                    if (E1RmCalculator.CanEstimateFrom(weight, reps, rir))
                    {
                        yield return (weight, reps, rir);
                    }
                }
            }
        }
    }
}
