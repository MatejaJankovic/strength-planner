using StrengthPlanner.Domain.Enums;

namespace StrengthPlanner.Domain.Algorithms;

/// <summary>Base rep range and target RIR a goal prescribes, before periodization shifts it.</summary>
public sealed record GoalPrescription(int RepRangeMin, int RepRangeMax, int TargetRir);

/// <summary>
/// Translates a training goal into the rep range and proximity to failure it asks for.
///
/// Strength lives in low reps against heavy load; hypertrophy in the middle range with a
/// rep or two left in reserve. Both numbers are training rules, not configuration, which is
/// why they live in the domain: the generator writes them into the first block, and the
/// deload logic needs the same values later to work out what a week should look like once
/// fatigue has rearranged the block.
///
/// Maintenance keeps the load of a hypertrophy block and asks for less of it: 6-10 reps with
/// three in reserve. By Epley a set is worth reps + reserve, and 6 + 3 and 10 + 3 are the same
/// 9 to 13 that 8 + 1 and 12 + 1 are, so the weight on the bar is the one the hypertrophy block
/// used, for two fewer reps and two more in hand. Intensity is what holds strength and size
/// when volume and frequency are cut (Spiering et al. 2021; Bickel et al. 2011, both read
/// through their abstracts), and the reserve is what keeps the block from being training in its own right. Three is also the
/// largest reserve a set still counts as a full set at and still yields a maximum from
/// (<see cref="TrainingConstants.E1RmMaxRir"/>).
/// </summary>
public static class GoalPrescriptions
{
    public static GoalPrescription ForGoal(Goal goal) => goal switch
    {
        Goal.Strength => new GoalPrescription(RepRangeMin: 3, RepRangeMax: 6, TargetRir: 2),
        Goal.Hypertrophy => new GoalPrescription(RepRangeMin: 8, RepRangeMax: 12, TargetRir: 1),
        Goal.Maintenance => new GoalPrescription(RepRangeMin: 6, RepRangeMax: 10, TargetRir: 3),
        _ => throw new ArgumentOutOfRangeException(nameof(goal), goal, "Unsupported training goal.")
    };

    /// <summary>
    /// The same prescription, narrowed to what one exercise should actually carry.
    ///
    /// A block goal describes how the lifter intends to get stronger, and strength is
    /// expressed in the movements that can carry load. An isolation exercise cannot: a set
    /// of three lateral raises is not a test of force production, it is a way to load a
    /// shoulder joint with a weight the muscle was never the limiting factor for. The
    /// handbook puts compounds and isolations on opposite sides of exactly this line, and
    /// most of a strength session is isolations - all of which used to be prescribed at 3-6
    /// reps, and at 3-4 in the intensity week.
    ///
    /// So the rep range follows the exercise and the target RIR follows the block. Reserve
    /// is how hard the week is meant to be, and that is a property of the week, not of the
    /// movement; keeping it from the goal is also what lets the deload restore a plan from
    /// one number per block.
    ///
    /// The same holds for a compound that cannot carry a low range
    /// (<paramref name="suitsLowReps"/> false) - see <see cref="CarriesTheGoalRange"/>.
    ///
    /// An isolation carries the same 8-12 in either block. Between #91 and #200 it was 10-20, for the sake of light
    /// dumbbells: by Epley that range absorbs a 2 kg step from 8 kg up, and 8-12 only from 16 kg. The owner found
    /// twenty reps too many, and chose 8-12 knowing that cost. Below it the longer rep target does the work
    /// (<see cref="StepAbsorption.RepsToEarnStep(decimal, decimal, int, int, int)"/>), so a light dumbbell still does
    /// not jump to a load the lifter cannot finish.
    /// </summary>
    public static GoalPrescription ForExercise(Goal goal, ExerciseType type, bool suitsLowReps)
    {
        RequireRepetitions(type);

        var goalPrescription = ForGoal(goal);

        if (CarriesTheGoalRange(goal, type, suitsLowReps))
        {
            return goalPrescription;
        }

        // Izolacija, i složena vežba koja ne podnosi nizak opseg: pomoćni rad u opsegu hipertrofije.
        var accessory = ForGoal(Goal.Hypertrophy);

        return goalPrescription with
        {
            RepRangeMin = accessory.RepRangeMin,
            RepRangeMax = accessory.RepRangeMax
        };
    }

    /// <summary>
    /// Whether reaching the top of the rep range raises the load. It does in a block that builds
    /// something, and not in one that keeps it: double progression is how a load grows, and a
    /// maintenance block is the one whose loads are held (Spiering et al. 2021 find intensity
    /// the variable that decides whether strength and size are kept).
    /// </summary>
    public static bool StepsLoadAtTopOfRange(Goal goal)
    {
        return goal != Goal.Maintenance;
    }

    /// <summary>
    /// Whether a completed week of a block with this goal moves the lifter's volume limits.
    ///
    /// Not a maintenance block. Its volume sits at MEV on purpose, so a week says nothing about
    /// MAV (judged only from a week near it) or about raising MRV (only from a week near it),
    /// and what it does say about the rest is wrong more often than right: a week at MEV is "at
    /// least the minimum" for the recovery rule that lowers MRV, so tiredness caused by a busy
    /// stretch would lower it, and strength that merely recovers after a hard block would lower
    /// MEV and with it the next maintenance target. Measured in
    /// <c>docs/features/maintenance-goal.md</c>.
    /// A goal that is unknown (the mesocycle was not found) learns nothing.
    /// </summary>
    public static bool LearnsVolumeLimits(Goal? goal)
    {
        return goal is Goal.Strength or Goal.Hypertrophy;
    }

    /// <summary>
    /// Most sets one exercise carries in one workout of such a block, whatever the wave through the block or volume
    /// balancing would add, or null when it has no limit. An isolation has one in every block; any other exercise only
    /// the one it brings itself (<c>Exercise.MaxSets</c>, the deadlift), and not where it is a main lift, which is what
    /// a strength block is for. A deadlift at 8-12 in a strength block is accessory work and keeps the limit. The limit is written on the plan when the block is generated, so a change of it
    /// reaches the next block and leaves a running one alone.
    /// </summary>
    public static int? MaxSetsPerWorkout(Goal goal, ExerciseType type, int? exerciseMaxSets, int baseRepRangeMax)
    {
        if (type != ExerciseType.Isolation)
        {
            return IsMainLift(goal, type, baseRepRangeMax) ? null : exerciseMaxSets;
        }

        return goal == Goal.Strength ? TrainingConstants.IsolationMaxSetsInStrength : TrainingConstants.IsolationMaxSets;
    }

    /// <summary>
    /// Most reps a custom template may prescribe to an exercise of this type: twenty for an
    /// isolation, and the Epley cap for a compound - whose sets are read
    /// for an estimate by the strength trend, the records and the fatigue score.
    /// </summary>
    public static int MaxTemplateReps(ExerciseType type)
    {
        RequireRepetitions(type);

        return type == ExerciseType.Isolation ? TrainingConstants.IsolationMaxReps : TrainingConstants.EpleyRepCap;
    }

    /// <summary>
    /// An exercise done for time has no rep range. Asked for one, this throws instead of answering with a
    /// compound's: a caller that forgot the case would otherwise prescribe 8-12 repetitions of a plank and
    /// nothing would say so. Its prescription comes from <see cref="ExercisePrescriptions.For"/>.
    /// </summary>
    private static void RequireRepetitions(ExerciseType type)
    {
        if (type == ExerciseType.Timed)
        {
            throw new ArgumentException("An exercise done for time has no rep range.", nameof(type));
        }
    }

    /// <summary>
    /// Whether this exercise carries the block's own rep range: every compound in a
    /// hypertrophy block, and in a strength block only a compound that can be loaded for a
    /// set of three to six. An isolation never does.
    ///
    /// Not every compound can. The handbook says unilateral work is <i>"nije idealna za
    /// razvoj apsolutne snage"</i> and that a low range <i>"može narušiti tehniku, naročito
    /// kod vežbi sa nestabilnim uslovima"</i>; a goblet squat is limited by the heaviest
    /// dumbbell a lifter can hold, and a push-up has no load to add. Measured before this
    /// rule, an advanced lifter's Legs Specialization strength block put three of its five
    /// compound slots - Bulgarian split squat, single-leg RDL, step-up - at 3-6 reps, and no
    /// bilateral squat or hinge at all. Those exercises now keep the accessory range, and
    /// set balancing is free to move them like any other accessory.
    /// </summary>
    public static bool CarriesTheGoalRange(Goal goal, ExerciseType type, bool suitsLowReps)
    {
        return type == ExerciseType.Compound && (goal != Goal.Strength || suitsLowReps);
    }

    /// <summary>
    /// A catalog lift that a strength block programs as a strength lift: a compound that can
    /// be loaded for three to six. It decides a built-in template's rep range and which lifts
    /// open a strength session; <see cref="IsMainLift"/> decides what balancing may move.
    /// </summary>
    public static bool IsStrengthLift(Goal goal, ExerciseType type, bool suitsLowReps)
    {
        return goal == Goal.Strength && type == ExerciseType.Compound && suitsLowReps;
    }

    /// <summary>
    /// A planned exercise that carries a strength block's own prescription: a compound whose
    /// base range sits in the strength range. Its sets are the block's work, so volume
    /// balancing leaves them where periodization put them
    /// (<see cref="ExerciseSetSlot.IsMainLift"/>) and moves the accessory work around them.
    ///
    /// Read from the plan's range rather than from the catalog, because a custom template
    /// sets its own: a leg press the lifter entered at 8-12 is accessory work in their
    /// strength block, and a split squat they entered at 3-5 is the lift they chose to load.
    /// For a block generated from a built-in template by this version the two readings agree -
    /// its range comes from <see cref="ForExercise"/>, which gives 3-6 exactly to
    /// <see cref="IsStrengthLift"/>. A strength block generated earlier prescribed 3-6 to its
    /// unilateral lifts as well, and there they are main lifts: the block's own prescription
    /// says so, and balancing it by a rule the block was not written with would be the
    /// round-12 mistake of re-shaping a block in progress.
    /// </summary>
    public static bool IsMainLift(Goal goal, ExerciseType type, int baseRepRangeMax)
    {
        return goal == Goal.Strength
               && type == ExerciseType.Compound
               && baseRepRangeMax <= ForGoal(Goal.Strength).RepRangeMax;
    }
}
