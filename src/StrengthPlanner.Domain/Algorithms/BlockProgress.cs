namespace StrengthPlanner.Domain.Algorithms;

/// <summary>Sets of one exercise in one training week of a block.</summary>
public sealed record WeekOfSets(int WeekNumber, IReadOnlyList<StrengthSample> Sets);

/// <summary>How the strength in one exercise moved over a block.</summary>
/// <param name="FirstWeek">Week of the earlier set.</param>
/// <param name="LastWeek">Week of the later set.</param>
/// <param name="Pair">The two sets that were compared.</param>
/// <param name="ChangePercent">Change from the earlier to the later, rounded to a tenth of a percent.</param>
public sealed record BlockProgress(int FirstWeek, int LastWeek, StrengthPair Pair, decimal ChangePercent)
{
    /// <summary>
    /// The change between the two weeks furthest apart whose best sets are comparable, or null when no two are.
    ///
    /// Comparable means what it means to <see cref="StrengthChange"/>: a similar number of reps, or the same load
    /// above the Epley cap. The first version compared the best estimates whatever their reps, and read a compliant
    /// flat block, 107.5 kg x 12 and later 110 kg x 8, as a 7% decline (review of #187).
    ///
    /// Only the best set of each week takes part. The fatigue score compares neighbouring weeks, where the rep
    /// window has hardly moved; across a linear block it has, so the first set of an early week finds no
    /// counterpart, but its tired third set does, against a fresh one at the end. Simulated with a constant
    /// maximum and 0-4% lost per set, that read up to 9% of progress on average and 19% at worst in the linear
    /// models; the best sets read 1.1% and 2.6%, which is rounding to whole reps. Calibration sets, which the weekly rules leave out, take part here: such a set is the
    /// best one of its week, and without it a tired set would stand in for it.
    ///
    /// The last week that can be compared is taken, and not the best one: the best of several noisy readings is
    /// more often than not above the first, even when nothing changed.
    /// </summary>
    public static BlockProgress? Widest(IReadOnlyCollection<WeekOfSets> weeks)
    {
        ArgumentNullException.ThrowIfNull(weeks);

        var spans = weeks
            .SelectMany(first => weeks
                .Where(last => last.WeekNumber > first.WeekNumber)
                .Select(last => (First: first, Last: last)))
            .OrderByDescending(span => span.Last.WeekNumber - span.First.WeekNumber)
            .ThenByDescending(span => span.Last.WeekNumber);

        foreach (var (first, last) in spans)
        {
            if (StrengthChange.Pairs(BestOf(last), BestOf(first)).SingleOrDefault() is { } pair)
            {
                return new BlockProgress(
                    first.WeekNumber,
                    last.WeekNumber,
                    pair,
                    Math.Round(pair.ChangeShare * 100m, 1, MidpointRounding.AwayFromZero));
            }
        }

        return null;
    }

    /// <summary>
    /// The best set of the week, read on the Epley curve whatever its reps: 15 reps give no estimate, but they still say
    /// that the 11 reps two sets later were not the best the lifter had.
    /// </summary>
    private static IEnumerable<StrengthSample> BestOf(WeekOfSets week)
    {
        var calculator = new E1RmCalculator();

        return week.Sets
            .Where(set => set is { TotalLoadKg: > 0, Reps: > 0, Rir: >= 0 and <= TrainingConstants.E1RmMaxRir })
            .OrderByDescending(set => calculator.ImpliedOneRepMax(set.TotalLoadKg, set.Reps, set.Rir))
            .Take(1);
    }
}
