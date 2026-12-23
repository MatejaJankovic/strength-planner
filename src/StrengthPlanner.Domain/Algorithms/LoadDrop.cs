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
    /// A deload overrides everything (<see cref="NextWeekLoad.For"/>). Otherwise a cause is named only if it lowered
    /// the load, which is checked by what the same rule gives without it:
    /// <list type="bullet">
    /// <item>the estimate held back is the cause when it accounts for more of the drop than what would remain if the
    /// load were planned from it;</item>
    /// <item>the next prescription is the cause when it asks for more reps or reserve and takes the load below what
    /// progression asked for;</item>
    /// <item>the workout is the cause when progression itself lowered the load.</item>
    /// </list>
    ///
    /// A drop smaller than one step is rounding: a load typed between two steps (81 kg on a 2.5 kg step) goes
    /// back to the grid after a workout done exactly to plan. "Fell" therefore means by a step or more, in every
    /// comparison.
    /// </summary>
    /// <param name="liftedKg">The reference load of the workout.</param>
    /// <param name="nextKg">The load of the next workout, or null when there is none.</param>
    /// <param name="progressionKg">What progression proposed for the lifted load.</param>
    /// <param name="nextFromTodayKg">
    /// What the next load would be from today's best estimate, when the maximum planned from is below it; null when
    /// nothing was held back.
    /// </param>
    /// <param name="weightStepKg">Smallest load increment of the exercise.</param>
    /// <param name="current">Prescription the workout was done against.</param>
    /// <param name="next">Prescription of the next workout.</param>
    /// <param name="nextIsDeload">Whether the next workout is in a deload week.</param>
    public static LoadDropCause? Explain(
        decimal liftedKg,
        decimal? nextKg,
        decimal progressionKg,
        decimal? nextFromTodayKg,
        decimal weightStepKg,
        LoadPrescription current,
        LoadPrescription next,
        bool nextIsDeload)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(next);

        if (nextKg is not { } nextLoadKg || nextLoadKg >= liftedKg)
        {
            return null;
        }

        if (nextIsDeload)
        {
            return LoadDropCause.Deload;
        }

        if (!Fell(nextLoadKg))
        {
            return null;
        }

        if (nextFromTodayKg is { } fromTodayKg && fromTodayKg - nextLoadKg > liftedKg - fromTodayKg)
        {
            return LoadDropCause.UnconfirmedRecord;
        }

        // Kad je procena izostavljena, a glavni deo pada nije njen, propis se sudi po težini iz nje.
        if (next.RepRangeMin + next.TargetRir > current.RepRangeMin + current.TargetRir
            && (nextFromTodayKg ?? nextLoadKg) < progressionKg)
        {
            return LoadDropCause.LighterPrescription;
        }

        return Fell(progressionKg) ? LoadDropCause.HarderThanPlanned : null;

        bool Fell(decimal loadKg) => liftedKg - loadKg >= weightStepKg;
    }
}
