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
    /// The change between the two weeks furthest apart that hold comparable sets, or null when no two weeks do.
    ///
    /// Comparable means what it means to the fatigue score and the volume limits (<see cref="StrengthChange"/>): a
    /// similar number of reps, or the same load above the Epley cap. The first version compared the best
    /// estimate of the first week with that of the last, and read a compliant flat block, 107.5 kg x 12 and
    /// later 110 kg x 8, as a 7% decline (review of #187).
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
            if (StrengthChange.Pairs(last.Sets, first.Sets).SingleOrDefault() is { } pair)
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
}
