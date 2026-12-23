using StrengthPlanner.Domain.Algorithms;

namespace StrengthPlanner.Tests;

/// <summary>Promena procenjenog maksimuma kroz blok: prva i poslednja nedelja koja procenu ima.</summary>
public class BlockProgressTests
{
    [Fact]
    public void Between_TakesTheBestOfTheFirstAndOfTheLastWeek_InAnyOrder()
    {
        var progress = BlockProgress.Between(
        [
            new WeeklyEstimate(5, 104m),
            new WeeklyEstimate(2, 98m),
            new WeeklyEstimate(3, 120m),
            new WeeklyEstimate(2, 100m),
            new WeeklyEstimate(5, 106.25m)
        ]);

        // Nedelja 3 je najbolja, ali se ne poredi: najbolja od više procena je iznad prve i kad se ništa nije promenilo.
        Assert.Equal(new BlockProgress(2, 100m, 5, 106.25m, 6.3m), progress);
    }

    [Fact]
    public void Between_ShowsADeclineAsOne()
    {
        Assert.Equal(-5m, BlockProgress.Between([new WeeklyEstimate(1, 100m), new WeeklyEstimate(4, 95m)])?.ChangePercent);
    }

    [Fact]
    public void Between_ASingleWeek_HasNothingToCompare()
    {
        Assert.Null(BlockProgress.Between([]));
        Assert.Null(BlockProgress.Between([new WeeklyEstimate(1, 100m), new WeeklyEstimate(1, 105m)]));
        Assert.Null(BlockProgress.Between([new WeeklyEstimate(1, 0m), new WeeklyEstimate(2, 105m)]));
    }
}
