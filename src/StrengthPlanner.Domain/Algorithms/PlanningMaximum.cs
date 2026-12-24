namespace StrengthPlanner.Domain.Algorithms;

/// <summary>
/// The maximum the next loads are worked out from, read from the sets of one workout. It is the inverse of
/// <see cref="StartingLoad"/>: a lifter who does exactly what a maximum prescribed gets the same maximum back.
/// </summary>
public static class PlanningMaximum
{
    /// <summary>
    /// The estimate of the workout (<see cref="E1RmCalculator.BestPlanningEstimate"/>), or the maximum known before it when the
    /// workout says nothing against it.
    ///
    /// The load was rounded down to the step, so sets done exactly as asked imply a slightly lower maximum than the one the load
    /// came from. That is the rounding, not the lifter. Stored as it is, it was rounded down again in the next block: with
    /// hypertrophy and strength blocks in turn on a machine that moves by 5 kg, the load fell by 17% over the years.
    /// A lighter load than the maximum gives, a missed rep or less reserve than asked is evidence, and then the estimate stands.
    /// It also stands while such a workout is among those the maximum is chosen from
    /// (<see cref="OneRepMaxBaseline.SelectUndisputed"/>).
    /// </summary>
    /// <param name="calculator">Estimates and working loads.</param>
    /// <param name="sets">The sets of one exercise in the order they were done.</param>
    /// <param name="asked">
    /// What the week asked for, with the sets the load was worked out for (<see cref="SetFatigue.SetsBehindTheLoad"/>).
    /// </param>
    /// <param name="knownKg">The undisputed maximum to plan from before this workout, or null.</param>
    /// <param name="weightStepKg">Smallest load increment of the exercise.</param>
    public static decimal? From(
        E1RmCalculator calculator,
        IReadOnlyList<LoggedSet> sets,
        LoadPrescription asked,
        decimal? knownKg,
        decimal weightStepKg)
    {
        ArgumentNullException.ThrowIfNull(calculator);
        ArgumentNullException.ThrowIfNull(asked);

        var estimateKg = calculator.BestPlanningEstimate(sets, asked.Sets);
        if (estimateKg is null || knownKg is null || knownKg <= estimateKg)
        {
            return estimateKg;
        }

        var load = WorkingLoad.Select(sets)!;
        var offeredKg = StartingLoad.FromOneRepMax(calculator, knownKg, asked, load.ReferenceBodyweightLoadKg, weightStepKg);
        var doneAsAsked = load.ReferenceWeightKg >= offeredKg
                          && load.WorkingSets.All(set => set.Reps >= asked.RepRangeMin && set.Rir >= asked.TargetRir);

        return doneAsAsked ? knownKg : estimateKg;
    }
}
