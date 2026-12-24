using StrengthPlanner.Domain.Enums;

namespace StrengthPlanner.Domain.Algorithms;

/// <summary>How long one set of an exercise done for time lasts, in seconds.</summary>
public sealed record HoldRange(int SecondsMin, int SecondsMax)
{
    /// <summary>What such an exercise is prescribed when a template says nothing, in every block.</summary>
    public static readonly HoldRange Default = new(TrainingConstants.HoldSecondsMin, TrainingConstants.HoldSecondsMax);
}

/// <summary>
/// What a block prescribes for one exercise in one week, together with the base range it was
/// prescribed from. The base is stored on the plan (<c>BaseRepRangeMin/Max</c>), because a
/// week's shifted range cannot be turned back into it.
///
/// <paramref name="Hold"/> is set for an exercise done for time, and only for one: then the rep
/// ranges and the target RIR are zero, because it has neither.
///
/// <paramref name="MaxSets"/> is the most sets balancing may later give it (<c>ExercisePlan.MaxSets</c>).
/// </summary>
public sealed record ExercisePrescription(
    int BaseRepRangeMin,
    int BaseRepRangeMax,
    WeekPrescription Week,
    int MaxSets,
    HoldRange? Hold = null);

/// <summary>
/// The one place that says what a block prescribes for an exercise in a week.
///
/// The generator used to work this out inline while it built a block, and adding an exercise to a
/// block that is already running needs exactly the same numbers. Two copies would drift (the shape
/// of defect rounds 9 and 12 kept finding), so both read this.
///
/// The prescription is decided by four things: the goal and the exercise's own type (the base rep
/// range, <see cref="GoalPrescriptions.ForExercise"/>), the experience level (the starting number
/// of sets), and the periodization model with the week (the shift from that base). A lifter's own
/// template may carry a rep range and a number of sets of its own; those replace the derived ones.
///
/// An exercise done for time is prescribed seconds, the same in every week and every block: the model
/// moves only its sets (<see cref="Periodization.ForTimedWeek"/>).
/// </summary>
public static class ExercisePrescriptions
{
    /// <summary>
    /// The prescription of <paramref name="weekNumber"/> for an exercise of this type.
    /// <paramref name="templateRepRangeMin"/>, <paramref name="templateRepRangeMax"/> and
    /// <paramref name="templateSets"/> are what a custom template said, or null when it said
    /// nothing, which is always the case for an exercise added to a running block.
    /// <paramref name="templateHold"/> is the same for an exercise done for time.
    /// </summary>
    public static ExercisePrescription For(
        Goal goal,
        ExerciseType type,
        bool suitsLowReps,
        PeriodizationModel model,
        ExperienceLevel level,
        int weekNumber,
        int? templateRepRangeMin = null,
        int? templateRepRangeMax = null,
        int? templateSets = null,
        HoldRange? templateHold = null)
    {
        var baseSets = templateSets ?? ExperienceProgramming.StartingSetsPerExercise(level);

        // Granica ne dira broj koji je vežbač sam upisao u šablon: tada ona staje na njemu, a talas ga ne diže.
        var maxSets = Math.Max(baseSets, GoalPrescriptions.MaxSetsPerWorkout(goal, type));

        if (type == ExerciseType.Timed)
        {
            return new ExercisePrescription(
                0,
                0,
                Capped(Periodization.ForTimedWeek(model, level, weekNumber, baseSets), maxSets),
                maxSets,
                templateHold ?? HoldRange.Default);
        }

        // Izolacija u oba bloka ide 8-12, jer se snaga izražava u složenim pokretima; isto važi za složenu
        // vežbu koja nizak opseg ne podnosi. Vidi GoalPrescriptions.ForExercise.
        var exerciseSettings = GoalPrescriptions.ForExercise(goal, type, suitsLowReps);
        var baseRepRangeMin = templateRepRangeMin ?? exerciseSettings.RepRangeMin;
        var baseRepRangeMax = templateRepRangeMax ?? exerciseSettings.RepRangeMax;

        var week = Periodization.ForWeek(
            model,
            level,
            weekNumber,
            baseRepRangeMin,
            baseRepRangeMax,
            // RIR ostaje iz cilja, a ne iz vežbe: jedan ciljni RIR po bloku je ono što deload i povratak
            // oslobođene nedelje čitaju.
            GoalPrescriptions.ForGoal(goal).TargetRir,
            baseSets);

        return new ExercisePrescription(baseRepRangeMin, baseRepRangeMax, Capped(week, maxSets), maxSets);
    }

    /// <summary>
    /// Whether the block's base set count can be read back from a week that prescribes this many sets. A week that sits
    /// on a limit cannot tell: four sets may be four, or the five that <c>MaxSets</c> cut, and two may be the one that
    /// <see cref="Periodization.MinSets"/> raised.
    /// </summary>
    public static bool ShowsItsBase(int prescribedSets, int maxSets)
    {
        return prescribedSets > Periodization.MinSets && prescribedSets < maxSets;
    }

    /// <summary>A week's prescription held to the most sets its exercise may carry.</summary>
    public static WeekPrescription Capped(WeekPrescription week, int maxSets)
    {
        return week.Sets <= maxSets ? week : week with { Sets = maxSets };
    }
}
