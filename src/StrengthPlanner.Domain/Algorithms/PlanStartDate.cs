namespace StrengthPlanner.Domain.Algorithms;

/// <summary>
/// When a plan may start.
///
/// Report G5: a plan created with no date reached the server as a raw JSON error, and the year 0001
/// was accepted and shown as "od 1.1.0001.". A plan is something the lifter is about to train, so its
/// start lies within a year either way of today: far enough back to log a block that was already under
/// way, far enough ahead to plan a season.
/// </summary>
public static class PlanStartDate
{
    /// <summary>How far from today, in either direction, a plan may start.</summary>
    public const int WindowYears = 1;

    public static bool IsAllowed(DateTime start, DateTime today)
    {
        var day = start.Date;
        var reference = today.Date;
        return day >= reference.AddYears(-WindowYears) && day <= reference.AddYears(WindowYears);
    }
}
