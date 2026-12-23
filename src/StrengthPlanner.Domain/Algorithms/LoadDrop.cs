namespace StrengthPlanner.Domain.Algorithms;

/// <summary>Why the next load is lighter than the one just lifted.</summary>
public enum LoadDropCause
{
    /// <summary>The next workout is in a deload week.</summary>
    Deload,

    /// <summary>The next week asks for more reps or more reserve, which the same load would not leave.</summary>
    LighterPrescription,

    /// <summary>The workout as a whole was harder than prescribed, whatever its best set was.</summary>
    HarderThanPlanned,

    /// <summary>The next load follows the lifter's recent estimates, and today's best one stands above them.</summary>
    RecentEstimates
}

/// <summary>
/// Explains a proposal that goes down.
///
/// A record and an arrow pointing down can stand next to each other and both be right: the record is the best single
/// set, the proposal is about the whole workout and about what the next week asks for. The summary showed both
/// and said nothing (test report, December 2026).
/// </summary>
public static class LoadDrop
{
    /// <summary>
    /// The cause, or null when the load does not drop. The order follows <see cref="NextWeekLoad.For"/>: a deload
    /// overrides everything, then a changed prescription derives its own load, and only a week that asks for
    /// the same carries the progression result.
    ///
    /// The workout is blamed only for the drop progression asked for. A proposal below that comes from the
    /// maximum on file: measured live, a first heavy bench of 60 kg next to older estimates of about 3 kg was
    /// followed by 2.5 kg, while the hardest workout lowers a load by 10% at most.
    /// </summary>
    /// <param name="changeKg">Next load minus the one lifted (<see cref="NextWeekLoad.ChangeKg"/>).</param>
    /// <param name="liftedKg">The reference load of the workout.</param>
    /// <param name="progressionKg">What progression proposed for it, or null without sets.</param>
    /// <param name="current">Prescription the workout was done against.</param>
    /// <param name="next">Prescription of the next workout.</param>
    /// <param name="nextIsDeload">Whether the next workout is in a deload week.</param>
    public static LoadDropCause? Explain(
        decimal? changeKg,
        decimal? liftedKg,
        decimal? progressionKg,
        LoadPrescription current,
        LoadPrescription next,
        bool nextIsDeload)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(next);

        if (changeKg is not < 0)
        {
            return null;
        }

        if (nextIsDeload)
        {
            return LoadDropCause.Deload;
        }

        if (next.RepRangeMin + next.TargetRir > current.RepRangeMin + current.TargetRir)
        {
            return LoadDropCause.LighterPrescription;
        }

        return progressionKg < liftedKg && liftedKg + changeKg >= progressionKg
            ? LoadDropCause.HarderThanPlanned
            : LoadDropCause.RecentEstimates;
    }
}
