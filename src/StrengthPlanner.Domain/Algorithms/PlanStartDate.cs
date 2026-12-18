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

    /// <summary>
    /// One more day on each side, because the wizard checks the window from the lifter's calendar day and
    /// the server from the UTC one. Every time zone (UTC-12 to UTC+14) is at most one day away from UTC, so
    /// with this the server never refuses a date the wizard offered: at 00:30 in Belgrade the server's day
    /// is still yesterday, and the wizard's last allowed day would otherwise be refused.
    /// </summary>
    public const int ZoneToleranceDays = 1;

    /// <param name="start">The requested start.</param>
    /// <param name="today">The server's day, in UTC.</param>
    public static bool IsAllowed(DateTime start, DateTime today)
    {
        var day = start.Date;
        var reference = today.Date;
        return day >= reference.AddYears(-WindowYears).AddDays(-ZoneToleranceDays)
            && day <= reference.AddYears(WindowYears).AddDays(ZoneToleranceDays);
    }
}
