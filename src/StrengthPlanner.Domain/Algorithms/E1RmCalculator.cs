namespace StrengthPlanner.Domain.Algorithms;

/// <summary>
/// Calculates estimated one-rep max and derived working weights using the Epley formula.
/// </summary>
public sealed class E1RmCalculator
{
    /// <summary>
    /// Estimates one-rep max with Epley formula over effective reps (reps + RIR):
    /// 1RM = weight * (1 + (reps + rir) / 30). Epley assumes a set to failure, so reps
    /// left in reserve count as additional effective reps. Supported only up to the
    /// configured rep cap (actual reps), above which the estimate is unreliable.
    ///
    /// A single rep to failure is the maximum itself, not an estimate of it. Epley would
    /// read 100 kg x 1 at RIR 0 as 103.3 kg - a load the lifter has just shown they cannot
    /// lift twice, inflated by a formula meant to extrapolate from sets of several reps. The
    /// test-set screen accepts one rep, so this is the case it would otherwise get wrong. A
    /// single rep with reserve left still goes through Epley: it says the lifter had more.
    /// </summary>
    public decimal EstimateOneRepMax(decimal weight, int reps, int rir = 0)
    {
        if (reps > TrainingConstants.EpleyRepCap)
        {
            throw new ArgumentException(
                $"Epley estimate is supported only for {TrainingConstants.EpleyRepCap} reps or fewer.",
                nameof(reps));
        }

        if (reps == 1 && rir == 0)
        {
            return weight;
        }

        return ImpliedOneRepMax(weight, reps, rir);
    }

    /// <summary>
    /// The maximum a load implies on the Epley curve, with no rep cap - for trading reps for
    /// load between two prescriptions, never for a number that is stored or shown.
    ///
    /// Scaling a load from one rep target to another is a ratio on the curve, and the
    /// maximum cancels out of it. The cap on <see cref="EstimateOneRepMax"/> guards
    /// estimates - records, trends, the fatigue score - where an unreliable absolute value
    /// would be kept and compared. An isolation week of 12-20 that hands its load to a week
    /// of 10-18 needs only the ratio, and the cap used to throw there instead.
    /// </summary>
    public decimal ImpliedOneRepMax(decimal weight, int reps, int rir = 0)
    {
        if (rir < 0)
        {
            throw new ArgumentException("RIR cannot be negative.", nameof(rir));
        }

        var effectiveReps = reps + rir;
        return weight * (1 + effectiveReps / TrainingConstants.EpleyRepDivisor);
    }

    /// <summary>
    /// Whether a logged set may produce an e1RM estimate at all.
    ///
    /// Three conditions, and each one exists because the estimate would otherwise be
    /// fiction: there must be a load to scale, the rep count must stay inside the Epley
    /// range, and the set must have ended near failure. A set of 12 reps at RIR 5 reads
    /// 156.7 kg where the same set to failure reads 140 — a 12% invention that then lived
    /// in the 56-day window as the best estimate.
    ///
    /// Exposed as one predicate so that the session summary, the fatigue score and any
    /// later caller share a single definition.
    /// </summary>
    public static bool CanEstimateFrom(decimal loadKg, int reps, int rir)
    {
        return loadKg > 0
               && reps > 0
               && reps <= TrainingConstants.EpleyRepCap
               && rir >= 0
               && rir <= TrainingConstants.E1RmMaxRir;
    }

    /// <summary>
    /// Best estimate over the sets that may produce one, or null when none qualifies.
    /// A null result means no record, no personal best and no e1RM chip — the same path a
    /// session logged above the rep cap already took.
    ///
    /// Judged on <see cref="LoggedSet.TotalLoadKg"/>, so a pull-up logged with nothing added
    /// estimates from the body it lifted instead of failing the "there must be a load" test.
    /// </summary>
    public decimal? BestEstimate(IEnumerable<LoggedSet> sets)
    {
        ArgumentNullException.ThrowIfNull(sets);

        decimal? best = null;

        foreach (var set in sets)
        {
            if (!CanEstimateFrom(set.TotalLoadKg, set.Reps, set.Rir))
            {
                continue;
            }

            var estimate = EstimateOneRepMax(set.TotalLoadKg, set.Reps, set.Rir);
            if (best is null || estimate > best.Value)
            {
                best = estimate;
            }
        }

        return best;
    }

    /// <summary>
    /// The maximum to plan from: as <see cref="BestEstimate"/>, but a set that was not the first says more. Eight reps at
    /// one in reserve in the fourth set take a stronger lifter than the same eight in the first, by the allowance a load
    /// for four sets is given (<see cref="SetFatigue"/>).
    ///
    /// Never shown and never a record: one more set at the same load would raise it. Earlier sets count only if they were at
    /// least as heavy, so a warm-up that was logged does not. No set counts for more than
    /// <paramref name="prescribedSets"/>: balancing may ask for two more than the load was worked out for, and a lifter
    /// who logged them as asked would be planned heavier in every block.
    /// </summary>
    public decimal? BestPlanningEstimate(IReadOnlyList<LoggedSet> sets, int prescribedSets)
    {
        ArgumentNullException.ThrowIfNull(sets);

        decimal? best = null;

        for (var index = 0; index < sets.Count; index++)
        {
            var set = sets[index];
            if (BestEstimate([set]) is not { } estimate)
            {
                continue;
            }

            var number = 1 + sets.Take(index).Count(earlier => earlier.TotalLoadKg >= set.TotalLoadKg);
            var planning = estimate / SetFatigue.ShareLeft(Math.Min(number, prescribedSets));
            if (best is null || planning > best.Value)
            {
                best = planning;
            }
        }

        return best;
    }

    /// <summary>
    /// Calculates working weight by reversing Epley with effective reps = target reps + target RIR,
    /// then rounds to the exercise's load increment (2.5 kg when none is supplied).
    /// </summary>
    public decimal WorkingWeightFor(decimal oneRepMax, int targetReps, int targetRir, decimal? weightStepKg = null)
    {
        return WeightMath.RoundToStep(
            WorkingLoadFor(oneRepMax, targetReps, targetRir),
            weightStepKg ?? TrainingConstants.WeightStepKg);
    }

    /// <summary>
    /// The same working load, unrounded. Bodyweight exercises round in added space (the step
    /// exists on the belt, not on the body), so they need the raw total first.
    /// </summary>
    public decimal WorkingLoadFor(decimal oneRepMax, int targetReps, int targetRir)
    {
        var effectiveReps = targetReps + targetRir;

        return oneRepMax / (1 + effectiveReps / TrainingConstants.EpleyRepDivisor);
    }
}
