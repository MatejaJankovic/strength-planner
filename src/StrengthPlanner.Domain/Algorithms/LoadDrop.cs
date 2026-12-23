namespace StrengthPlanner.Domain.Algorithms;

/// <summary>Why the next load is lighter than the one just lifted.</summary>
public enum LoadDropCause
{
    /// <summary>The next workout is in a deload week.</summary>
    Deload,

    /// <summary>
    /// Today's best estimate stands too far above the others to be planned from yet
    /// (<see cref="OneRepMaxBaseline"/>), so the proposal comes from an earlier one.
    /// </summary>
    UnconfirmedRecord,

    /// <summary>The next week asks for more reps or more reserve, which the same load would not leave.</summary>
    LighterPrescription,

    /// <summary>The sets left fewer reps or less reserve than prescribed.</summary>
    HarderThanPlanned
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
    /// The cause, or null when the load does not drop or when no cause can be stated for certain: a missing
    /// sentence is better than a wrong one.
    ///
    /// The order follows <see cref="NextWeekLoad.For"/>. A deload overrides everything. A week with another
    /// prescription derives its load from the maximum on file, so what matters is whether that maximum is
    /// today's, and then what the week asks for. If neither explains it, the maximum is today's own and the week
    /// asks for no more than this one did: the load can only fall because the sets were short of the
    /// prescription. In a week that asks for the same, progression alone decides, and it lowers a load for the
    /// same reason.
    ///
    /// A drop smaller than one step is rounding: a load typed between two steps (81 kg on a 2.5 kg step) goes
    /// back to the grid after a workout done exactly to plan.
    /// </summary>
    /// <param name="changeKg">Next load minus the one lifted (<see cref="NextWeekLoad.ChangeKg"/>).</param>
    /// <param name="liftedKg">The reference load of the workout.</param>
    /// <param name="progressionKg">What progression proposed for it.</param>
    /// <param name="weightStepKg">Smallest load increment of the exercise.</param>
    /// <param name="recordHeldBack">Whether the maximum on file was used and is below today's best estimate.</param>
    /// <param name="current">Prescription the workout was done against.</param>
    /// <param name="next">Prescription of the next workout.</param>
    /// <param name="nextIsDeload">Whether the next workout is in a deload week.</param>
    public static LoadDropCause? Explain(
        decimal? changeKg,
        decimal? liftedKg,
        decimal progressionKg,
        decimal weightStepKg,
        bool recordHeldBack,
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

        if (!next.Matches(current))
        {
            if (recordHeldBack)
            {
                return LoadDropCause.UnconfirmedRecord;
            }

            if (next.RepRangeMin + next.TargetRir > current.RepRangeMin + current.TargetRir)
            {
                return LoadDropCause.LighterPrescription;
            }
        }

        return progressionKg < liftedKg && -changeKg >= weightStepKg ? LoadDropCause.HarderThanPlanned : null;
    }
}
