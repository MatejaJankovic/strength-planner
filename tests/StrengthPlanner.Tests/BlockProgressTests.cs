using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;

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

    /// <summary>
    /// Umorna treća serija prve nedelje ima isti broj ponavljanja kao sveža serija poslednje, ali nije ono što je vežbač te
    /// nedelje mogao (druga provera #187).
    /// </summary>
    [Fact]
    public void Widest_ReadsOnlyTheBestSetOfAWeek()
    {
        Assert.Null(BlockProgress.Widest([Week(1, (97.5m, 9, 1), (97.5m, 6, 1)), Week(5, (105m, 6, 1))]));
    }

    public static TheoryData<PeriodizationModel, int, int, int> Blocks()
    {
        var data = new TheoryData<PeriodizationModel, int, int, int>();
        foreach (var model in Enum.GetValues<PeriodizationModel>())
        {
            data.Add(model, 8, 12, 2);
            data.Add(model, 8, 12, 1);
            data.Add(model, 3, 6, 2);
            data.Add(model, 6, 10, 2);
        }

        return data;
    }

    /// <summary>
    /// Vežbač čija se snaga ne menja, a svaka serija ga umori za 0 do 4%, ne sme da izgleda ni jači ni slabiji. Ostaje
    /// zaokruživanje na celo ponavljanje: izmereno najviše 2,6% u jednom poređenju i 1,1% u proseku. Kad su se poredile sve
    /// serije, isti vežbač je čitan i kao 19% jači.
    /// </summary>
    [Theory]
    [MemberData(nameof(Blocks))]
    public void Widest_ALifterWhoStandsStill_ReadsAsStandingStill(PeriodizationModel model, int min, int max, int rir)
    {
        var calculator = new E1RmCalculator();
        var readings = new List<decimal>();

        for (var maximum = 60m; maximum <= 200m; maximum += 5m)
        {
            for (var loss = 0m; loss <= 0.04m; loss += 0.01m)
            {
                var weeks = Periodization.ForBlock(model, min, max, rir, 4)
                    .Where(week => !week.IsDeload)
                    .Select(week =>
                    {
                        var load = calculator.WorkingWeightFor(maximum, week.RepRangeMin, week.TargetRir);
                        return new WeekOfSets(week.WeekNumber, Enumerable.Range(0, week.Sets)
                            .Select(set => new StrengthSample(
                                Bench,
                                Math.Max(1, (int)((maximum * (1 - loss * set) / load - 1) * 30) - week.TargetRir),
                                week.TargetRir,
                                load))
                            .ToList());
                    })
                    .ToList();

                if (BlockProgress.Widest(weeks) is { } progress)
                {
                    readings.Add(progress.ChangePercent);
                }
            }
        }

        Assert.NotEmpty(readings);
        Assert.InRange(readings.Min(), -3m, 0m);
        Assert.InRange(readings.Max(), 0m, 3m);
        Assert.InRange(readings.Average(), -1.5m, 1.5m);
    }

    [Fact]
    public void Widest_ASingleWeek_HasNothingToCompare()
    {
        Assert.Null(BlockProgress.Widest([]));
        Assert.Null(BlockProgress.Widest([Week(1, (100m, 8, 1), (105m, 8, 1))]));
    }
}
