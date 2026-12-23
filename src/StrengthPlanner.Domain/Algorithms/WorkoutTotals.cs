namespace StrengthPlanner.Domain.Algorithms;

/// <summary>One performed set, as the workout totals read it.</summary>
/// <param name="TotalLoadKg">Load moved, the body portion included.</param>
/// <param name="Reps">Reps done.</param>
/// <param name="PerformedAt">When the set was done.</param>
public sealed record TimedSet(decimal TotalLoadKg, int Reps, DateTime PerformedAt);

/// <summary>What a finished workout adds up to: sets, tonnage and how long it took.</summary>
/// <param name="SetCount">Sets logged.</param>
/// <param name="TonnageKg">Load times reps over every set, the body portion included, as in analytics.</param>
/// <param name="DurationMinutes">Minutes from the first logged set to the last, or null when they say nothing.</param>
public sealed record WorkoutTotals(int SetCount, decimal TonnageKg, int? DurationMinutes)
{
    /// <summary>
    /// Totals of one workout.
    ///
    /// The moment a workout was started is not stored, so the duration runs from the first set to the last and
    /// is named that way on the screen: warming up before the first set is not in it. A single set, or sets typed in
    /// within the same minute, have no duration. Neither does a span longer than
    /// <see cref="TrainingConstants.MaxWorkoutMinutes"/>: that is a workout left open and finished later.
    /// </summary>
    public static WorkoutTotals Of(IReadOnlyCollection<TimedSet> sets)
    {
        ArgumentNullException.ThrowIfNull(sets);

        if (sets.Count == 0)
        {
            return new WorkoutTotals(0, 0m, null);
        }

        var minutes = (int)Math.Round(
            (sets.Max(set => set.PerformedAt) - sets.Min(set => set.PerformedAt)).TotalMinutes,
            MidpointRounding.AwayFromZero);

        return new WorkoutTotals(
            sets.Count,
            sets.Sum(set => set.TotalLoadKg * set.Reps),
            minutes is >= 1 and <= TrainingConstants.MaxWorkoutMinutes ? minutes : null);
    }
}
