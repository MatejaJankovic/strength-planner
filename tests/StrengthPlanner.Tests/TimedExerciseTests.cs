using StrengthPlanner.Application.Templates;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;

namespace StrengthPlanner.Tests;

/// <summary>
/// An exercise done for time is prescribed seconds. Everything that works from repetitions must refuse it rather than
/// read its zero rep range as the heaviest one there is.
/// </summary>
public class TimedExerciseTests
{
    public static TheoryData<Goal, PeriodizationModel, ExperienceLevel> Blocks()
    {
        var data = new TheoryData<Goal, PeriodizationModel, ExperienceLevel>();
        foreach (var goal in Enum.GetValues<Goal>())
        foreach (var model in Enum.GetValues<PeriodizationModel>())
        foreach (var level in Enum.GetValues<ExperienceLevel>())
        {
            data.Add(goal, model, level);
        }

        return data;
    }

    /// <summary>
    /// The seconds are the same in every week of every block; only the sets follow the model. They are compared with the
    /// strength range's, which never reaches the rep cap, so it carries the set wave and no bonus set.
    /// </summary>
    [Theory]
    [MemberData(nameof(Blocks))]
    public void TheSecondsStay_AndTheSetsFollowTheBlock(Goal goal, PeriodizationModel model, ExperienceLevel level)
    {
        var baseSets = ExperienceProgramming.StartingSetsPerExercise(level);

        for (var week = 1; week <= Periodization.DurationWeeks(model); week++)
        {
            var prescribed = ExercisePrescriptions.For(goal, ExerciseType.Timed, suitsLowReps: true, exerciseMaxSets: null, model, level, week);

            Assert.Equal(new HoldRange(30, 60), prescribed.Hold);
            Assert.Equal((0, 0), (prescribed.BaseRepRangeMin, prescribed.BaseRepRangeMax));
            Assert.Equal((0, 0, 0), (prescribed.Week.RepRangeMin, prescribed.Week.RepRangeMax, prescribed.Week.TargetRir));

            var inReps = Periodization.ForWeek(model, level, week, 3, 6, 2, baseSets);
            Assert.Equal((week, inReps.Sets, inReps.IsDeload), (prescribed.Week.WeekNumber, prescribed.Week.Sets, prescribed.Week.IsDeload));
        }
    }

    [Fact]
    public void TheLiftersOwnSetsAndSeconds_ReplaceTheDerivedOnes()
    {
        var prescribed = ExercisePrescriptions.For(
            Goal.Hypertrophy,
            ExerciseType.Timed,
            suitsLowReps: false,
            exerciseMaxSets: null,
            PeriodizationModel.Flat,
            ExperienceLevel.Intermediate,
            weekNumber: 1,
            templateSets: 5,
            templateHold: new HoldRange(20, 40));

        Assert.Equal((5, new HoldRange(20, 40)), (prescribed.Week.Sets, prescribed.Hold));
    }

    [Fact]
    public void AnExerciseDoneForRepetitions_HasNoSeconds()
    {
        Assert.Null(ExercisePrescriptions.For(
            Goal.Strength, ExerciseType.Isolation, false, null, PeriodizationModel.Flat, ExperienceLevel.Advanced, 1).Hold);
    }

    [Fact]
    public void EveryRuleOfRepetitions_RefusesAnExerciseWithoutThem()
    {
        var set = new WorkingSet(0, 0);

        Assert.Throws<ArgumentException>(() => GoalPrescriptions.ForExercise(Goal.Strength, ExerciseType.Timed, true));
        Assert.Throws<ArgumentException>(() => GoalPrescriptions.MaxTemplateReps(ExerciseType.Timed));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LoadPrescription(0, 0, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RirSample(set, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProgressionEngine().ComputeNext(20m, [set], 0, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => StartingLoad.FromOneRepMax(new E1RmCalculator(), 100m, new LoadPrescription(0, 0, 0, 1), 0m, 2.5m));
    }

    /// <summary>A hold is logged with zero in reserve, so it counts as a whole set, and it says nothing about a maximum.</summary>
    [Fact]
    public void AHold_IsAWholeSet_AndNoEstimate()
    {
        Assert.Equal(1m, StimulativeVolume.CreditFor(rir: 0, isFailure: false));
        Assert.False(E1RmCalculator.CanEstimateFrom(loadKg: 40m, reps: 0, rir: 0));
    }

    [Fact]
    public void ThePlank_IsDoneForTime_AndNoBuiltInTemplateHoldsSuchAnExercise()
    {
        Assert.Equal(ExerciseType.Timed, ExerciseCatalog.Find("Plank")!.Type);
        Assert.All(
            WorkoutTemplateCatalog.GetAll().SelectMany(template => template.Days).SelectMany(day => day.Exercises),
            name => Assert.NotEqual(ExerciseType.Timed, ExerciseCatalog.Find(name)!.Type));
    }
}
