namespace StrengthPlanner.Domain.Algorithms;

/// <summary>
/// When a finished workout happened, for ordering and for the screen.
///
/// Workouts finished before the completion time was stored have only their sets to say when they
/// were done, and a skipped one has not even that, so the date comes from the best source there
/// is, and says whether it is a real one.
/// </summary>
public static class HistoryDate
{
    public readonly record struct WorkoutDate(DateTime Value, bool Known);

    /// <summary>
    /// When a completed workout was done: its last set or its completion time, whichever came first. Null when
    /// neither is known.
    ///
    /// Completion alone is not enough. A workout lifted with no connection can be finished only once its sets are
    /// sent, and one can simply be forgotten and finished the next morning; both would be dated a day late. The
    /// set alone is not either: with all its sets deleted in a correction, the new ones carry the time they
    /// were typed.
    /// </summary>
    public static DateTime? DoneAt(DateTime? completedAt, DateTime? lastSetAt)
    {
        return completedAt is not null && lastSetAt is not null
            ? Min(completedAt.Value, lastSetAt.Value)
            : completedAt ?? lastSetAt;
    }

    /// <summary>
    /// In order of trust: when it was done (<see cref="DoneAt"/>), a date the plan gave the workout
    /// (a promise, not a fact), and last the week of the block it was planned for.
    ///
    /// A date taken from the plan is never later than <paramref name="now"/>. A workout in the
    /// history is over, and a skip is something that already happened, so a week that lies ahead
    /// would put it above everything that was actually done.
    /// </summary>
    public static WorkoutDate Of(
        DateTime? completedAt,
        DateTime? lastSetAt,
        DateTime? plannedDate,
        DateTime blockStart,
        int weekNumber,
        DateTime now)
    {
        if (DoneAt(completedAt, lastSetAt) is { } doneAt)
        {
            return new WorkoutDate(doneAt, true);
        }

        if (plannedDate is not null)
        {
            return new WorkoutDate(Min(plannedDate.Value, now), false);
        }

        return new WorkoutDate(Min(blockStart.AddDays(7 * (weekNumber - 1)), now), false);
    }

    private static DateTime Min(DateTime first, DateTime second) => first <= second ? first : second;
}
