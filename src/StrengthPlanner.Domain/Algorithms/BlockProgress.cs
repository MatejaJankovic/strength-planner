namespace StrengthPlanner.Domain.Algorithms;

/// <summary>Best estimated maximum of one exercise in one training week of a block.</summary>
public sealed record WeeklyEstimate(int WeekNumber, decimal EstimateKg);

/// <summary>How the estimated maximum of one exercise moved over a block.</summary>
/// <param name="FirstWeek">First training week with an estimate.</param>
/// <param name="FirstKg">Best estimate of that week.</param>
/// <param name="LastWeek">Last training week with an estimate.</param>
/// <param name="LastKg">Best estimate of that week.</param>
/// <param name="ChangePercent">Change from the first to the last, rounded to a tenth of a percent.</param>
public sealed record BlockProgress(int FirstWeek, decimal FirstKg, int LastWeek, decimal LastKg, decimal ChangePercent)
{
    /// <summary>
    /// The change between the first and the last week that can be compared, or null when the estimates come from a
    /// single week.
    ///
    /// The last week is taken and not the best one: comparing the first week with the best of all would show
    /// every block as progress, since the best of several noisy readings is above the first one even when
    /// nothing changed. The best stays visible as a record, which is a different claim.
    /// </summary>
    public static BlockProgress? Between(IReadOnlyCollection<WeeklyEstimate> estimates)
    {
        ArgumentNullException.ThrowIfNull(estimates);

        var byWeek = estimates
            .Where(estimate => estimate.EstimateKg > 0)
            .GroupBy(estimate => estimate.WeekNumber)
            .OrderBy(week => week.Key)
            .Select(week => new WeeklyEstimate(week.Key, week.Max(estimate => estimate.EstimateKg)))
            .ToList();

        if (byWeek.Count < 2)
        {
            return null;
        }

        var first = byWeek[0];
        var last = byWeek[^1];

        return new BlockProgress(
            first.WeekNumber,
            first.EstimateKg,
            last.WeekNumber,
            last.EstimateKg,
            Math.Round((last.EstimateKg - first.EstimateKg) / first.EstimateKg * 100m, 1, MidpointRounding.AwayFromZero));
    }
}
