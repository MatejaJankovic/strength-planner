using StrengthPlanner.Domain.Algorithms;

namespace StrengthPlanner.Tests;

/// <summary>Promena snage kroz blok: dve najudaljenije nedelje koje imaju uporedive serije.</summary>
public class BlockProgressTests
{
    private static readonly Guid Bench = Guid.NewGuid();

    private static WeekOfSets Week(int number, params (decimal Kg, int Reps, int Rir)[] sets)
    {
        return new WeekOfSets(number, sets.Select(set => new StrengthSample(Bench, set.Reps, set.Rir, set.Kg)).ToList());
    }

    [Fact]
    public void Widest_ComparesTheFurthestWeeks_InAnyOrder_AndNotTheBestOne()
    {
        var progress = BlockProgress.Widest([Week(5, (105m, 8, 1)), Week(1, (100m, 8, 1), (90m, 8, 1)), Week(3, (120m, 8, 1))]);

        Assert.NotNull(progress);
        Assert.Equal((1, 5), (progress.FirstWeek, progress.LastWeek));
        Assert.Equal((100m, 105m), (progress.Pair.Previous.TotalLoadKg, progress.Pair.Current.TotalLoadKg));
        Assert.Equal(5m, progress.ChangePercent);
    }

    /// <summary>
    /// Pregled #187: 107.5 x 12 pa 110 x 8 je blok odrađen po planu, a najbolje procene su čitale -7,2%. Četiri
    /// ponavljanja razlike se ne porede; prva nedelja se tada poredi sa drugom, gde ima šta.
    /// </summary>
    [Fact]
    public void Widest_DoesNotReadTheTopAndTheFloorOfTheRangeAsADecline()
    {
        Assert.Null(BlockProgress.Widest([Week(1, (107.5m, 12, 1)), Week(3, (110m, 8, 1))]));

        var progress = BlockProgress.Widest([Week(1, (107.5m, 12, 1)), Week(2, (110m, 11, 1)), Week(3, (110m, 8, 1))]);
        Assert.Equal((1, 2), (progress!.FirstWeek, progress.LastWeek));
    }

    /// <summary>Izolacija od 15 ponavljanja nema procenu, ali ista težina sa više ponavljanja jeste napredak.</summary>
    [Fact]
    public void Widest_ReadsAnIsolationAtTheSameLoad()
    {
        var progress = BlockProgress.Widest([Week(1, (10m, 15, 1)), Week(4, (10m, 18, 1))]);

        Assert.Equal(6.5m, progress?.ChangePercent);
    }

    [Fact]
    public void Widest_ShowsADeclineAsOne_AndPrefersTheLaterOfEqualSpans()
    {
        Assert.Equal(-5m, BlockProgress.Widest([Week(1, (100m, 8, 1)), Week(4, (95m, 8, 1))])?.ChangePercent);

        var tie = BlockProgress.Widest([Week(1, (100m, 12, 0)), Week(2, (100m, 8, 0)), Week(3, (105m, 12, 0)), Week(4, (110m, 8, 0))]);
        Assert.Equal((2, 4), (tie!.FirstWeek, tie.LastWeek));
    }

    [Fact]
    public void Widest_ASingleWeek_HasNothingToCompare()
    {
        Assert.Null(BlockProgress.Widest([]));
        Assert.Null(BlockProgress.Widest([Week(1, (100m, 8, 1), (105m, 8, 1))]));
    }
}
