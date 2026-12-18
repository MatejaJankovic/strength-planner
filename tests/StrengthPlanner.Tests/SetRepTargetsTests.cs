using StrengthPlanner.Domain.Algorithms;

namespace StrengthPlanner.Tests;

/// <summary>The per-set rep target from the test report: "Prošli put: 10, 9, 8, 8", "danas 10, 9, 9, 8".</summary>
public class SetRepTargetsTests
{
    private const int Min = 8;
    private const int Rir = 2;

    /// <summary>Sets done exactly at the target reserve, so capacity equals reps.</summary>
    private static WorkingSet[] AtTarget(params int[] reps) => reps.Select(count => new WorkingSet(count, Rir)).ToArray();

    private static IReadOnlyList<int>? Targets(WorkingSet[] last, int setCount, int ceiling = 12) =>
        SetRepTargets.ForSameLoad(last, setCount, Min, Rir, ceiling);

    [Fact]
    public void TheReportsCase_AddsOneRepToTheEarliestWeakestSet()
    {
        Assert.Equal([10, 9, 9, 8], Targets(AtTarget(10, 9, 8, 8), 4));
    }

    [Theory]
    [InlineData(new[] { 8, 8, 8 }, new[] { 9, 8, 8 })]
    [InlineData(new[] { 12, 11, 10 }, new[] { 12, 11, 11 })]
    [InlineData(new[] { 9, 10, 10 }, new[] { 10, 10, 10 })]
    public void OnlyOneRepIsAddedPerSession(int[] last, int[] expected)
    {
        var targets = Targets(AtTarget(last), last.Length)!;

        Assert.Equal(expected, targets);
        Assert.Equal(last.Sum() + 1, targets.Sum());
    }

    [Fact]
    public void ASetAtTheCeiling_IsNotTheOneThatRises()
    {
        Assert.Equal([12, 12, 11], Targets(AtTarget(12, 12, 10), 3));
    }

    [Fact]
    public void EverySetAtTheCeiling_AsksForTheCeiling_BecauseLoadIsNext()
    {
        Assert.Equal([12, 12, 12], Targets(AtTarget(12, 12, 12), 3));
    }

    [Fact]
    public void RepsAboveTheCeiling_AreAskedForAtTheCeiling()
    {
        Assert.Equal([12, 12, 12], Targets(AtTarget(14, 13, 11), 3));
    }

    [Fact]
    public void ALightLoadWithAHigherCeiling_KeepsClimbing()
    {
        // 8 kg on a 2 kg step: the card aims at 17 reps, so 12s are not the end.
        Assert.Equal([13, 12, 12], Targets(AtTarget(12, 12, 12), 3, ceiling: 17));
    }

    [Fact]
    public void AnExtraSetToday_RepeatsTheLastSet()
    {
        // The fourth set repeats the last (8); the rep then goes to the earliest of the two eights.
        Assert.Equal([10, 9, 9, 8], Targets(AtTarget(10, 9, 8), 4));
    }

    [Fact]
    public void AMissingSetToday_IsDropped()
    {
        Assert.Equal([10, 10], Targets(AtTarget(10, 9, 8), 2));
    }

    /// <summary>
    /// Review of #182: 7, 7, 7 at RIR 3 is on target by effective RIR, so the load holds at 100 kg, and
    /// the targets were "8, 7, 7". Doing exactly that at RIR 2 lowers the load to 97.5.
    /// </summary>
    [Fact]
    public void NoTarget_IsBelowTheRangeFloor()
    {
        var last = new[] { new WorkingSet(7, 3), new WorkingSet(7, 3), new WorkingSet(7, 3) };

        var targets = Targets(last, 3)!;

        Assert.All(targets, target => Assert.True(target >= Min));
        Assert.Equal([9, 8, 8], targets);
    }

    /// <summary>
    /// Check of #182: 6, 6, 6 on target asked for 9, 8, 8. Reaching the floor is already the step up,
    /// and at target it holds the load, so no rep is added on top of it.
    /// </summary>
    [Fact]
    public void WhenTheFloorRaisesASet_NoRepIsAddedOnTop()
    {
        Assert.Equal([8, 8, 8], Targets(AtTarget(6, 6, 6), 3));
        Assert.Equal([10, 8, 8], Targets(AtTarget(10, 7, 6), 3));
    }

    /// <summary>
    /// Review of #182: a set to failure was asked for one rep more at the same load. Read at the target
    /// reserve it was worth fewer reps than it showed.
    /// </summary>
    [Fact]
    public void ASetToFailure_IsReadAtTheTargetReserve()
    {
        var last = new[] { new WorkingSet(10, 2), new WorkingSet(9, 2), new WorkingSet(9, 2), new WorkingSet(10, 0, IsFailure: true) };

        // The failed 10 is worth 8 at RIR 2, so it is the weakest set and gets the rep: 9, not 11.
        Assert.Equal([10, 9, 9, 9], Targets(last, 4));
    }

    [Fact]
    public void ReserveAboveTheTarget_CountsAsReps()
    {
        // 9 reps with 4 left, against a target of 2, is a set of 11.
        Assert.Equal([12, 11], Targets([new WorkingSet(9, 4), new WorkingSet(10, 3)], 2));
    }

    [Theory]
    [InlineData(0, 4, 12)]
    [InlineData(3, 0, 12)]
    [InlineData(3, 3, 0)]
    public void NothingToBuildFrom_GivesNoTargets(int lastCount, int setCount, int ceiling)
    {
        Assert.Null(SetRepTargets.ForSameLoad(AtTarget(Enumerable.Repeat(8, lastCount).ToArray()), setCount, Min, Rir, ceiling));
    }

    /// <summary>
    /// A property over many sessions: inside [floor, ceiling], never below last time's capacity when it
    /// was in range, and one rep more at most.
    /// </summary>
    [Fact]
    public void AcrossSessions_TargetsStayInsideTheRange_AndAddOneRepAtMost()
    {
        var random = new Random(182);
        for (var round = 0; round < 2_000; round++)
        {
            var min = random.Next(3, 13);
            var ceiling = random.Next(min, 21);
            var targetRir = random.Next(0, 4);
            var last = Enumerable.Range(0, random.Next(1, 7))
                .Select(_ => new WorkingSet(random.Next(1, 22), random.Next(0, 5)))
                .ToArray();

            var targets = SetRepTargets.ForSameLoad(last, last.Length, min, targetRir, ceiling)!;
            var bases = last
                .Select(set => Math.Clamp(SetRepTargets.CapacityAtTarget(set, min, targetRir), min, ceiling))
                .ToArray();

            Assert.All(targets, target => Assert.InRange(target, min, ceiling));
            Assert.All(targets.Zip(bases), pair => Assert.True(pair.First >= pair.Second));
            var raised = last.Any(set => SetRepTargets.CapacityAtTarget(set, min, targetRir) < min);
            Assert.Equal(raised || bases.All(value => value == ceiling) ? 0 : 1, targets.Sum() - bases.Sum());
        }
    }

    [Fact]
    public void CommonLoad_IsTheLoadOfEverySet_OrNothing()
    {
        Assert.Equal(77.5m, SetRepTargets.CommonLoad([77.5m, 77.5m, 77.5m]));
        Assert.Null(SetRepTargets.CommonLoad([77.5m, 80m]));
        Assert.Null(SetRepTargets.CommonLoad(Array.Empty<decimal>()));
    }
}
