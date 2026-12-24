using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.DTOs.Exercises;
using StrengthPlanner.Application.DTOs.Mesocycles;
using StrengthPlanner.Application.DTOs.OneRepMax;
using StrengthPlanner.Application.DTOs.Sessions;
using StrengthPlanner.Application.DTOs.SetLogs;
using StrengthPlanner.Application.DTOs.Templates;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Analytics;
using StrengthPlanner.Infrastructure.Exercises;
using StrengthPlanner.Infrastructure.Mesocycles;
using StrengthPlanner.Infrastructure.OneRepMax;
using StrengthPlanner.Infrastructure.Templates;
using StrengthPlanner.Infrastructure.TrainingLogs;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// An exercise done for time through the services: how it is prescribed and logged, and that no rule that reads
/// repetitions reads it. Those rules live in queries, so a domain test cannot see whether one of them forgot.
/// </summary>
public class TimedExerciseServiceTests
{
    private const PeriodizationModel Model = PeriodizationModel.LinearRising;
    private const ExperienceLevel Level = ExperienceLevel.Intermediate;
    private const int BaseSets = 3;
    private const int CurrentWeek = 3;

    /// <summary>How the hold beside the squat was prescribed and logged.</summary>
    public enum Hold
    {
        None,
        Seconds,

        /// <summary>From before the exercise was done for time: prescribed and logged in repetitions.</summary>
        Repetitions
    }

    public enum Squat
    {
        OnPlan,
        Easy,

        /// <summary>Half the sets to failure below the range: enough to pull a deload.</summary>
        Heavy,

        /// <summary>Two weeks in a row lighter for the same repetitions.</summary>
        Weaker
    }

    /// <summary>
    /// The same block with and without a hold for the same muscle, logged as badly as it can be: to failure, with less
    /// weight every week, and enough sets to reach MRV. Everything the squat gets has to come out the same. The volume limits
    /// are not in this list: see <see cref="HoldsCountTowardTheVolumeAWeekIsJudgedAt"/>.
    /// </summary>
    [Theory]
    [CombinatorialBlocks]
    public async Task AHold_ChangesNothingThatRepetitionsDecide(Squat squat, Hold hold)
    {
        var without = await FinishWeekAsync(squat, Hold.None);
        var with = await FinishWeekAsync(squat, hold);

        Assert.Equal(without, with);
    }

    /// <summary>
    /// The control for the test above: the same sets of an exercise that is done in repetitions change what the week
    /// decides beside every squat pattern, so the block is one where a rule that forgot the holds would show.
    /// </summary>
    [Theory]
    [InlineData(Squat.OnPlan)]
    [InlineData(Squat.Easy)]
    [InlineData(Squat.Heavy)]
    [InlineData(Squat.Weaker)]
    public async Task TheSameSetsOfAnIsolation_DoChangeWhatIsDecided(Squat squat)
    {
        var without = (await FinishWeekAsync(squat, Hold.None)).Split(Environment.NewLine);
        var with = (await FinishWeekAsync(squat, Hold.Repetitions, ExerciseType.Isolation)).Split(Environment.NewLine);

        // The reserve and failure share the limits read, and the weeks with their fatigue score and deload.
        Assert.NotEqual(without[1], with[1]);
        Assert.NotEqual(without[2], with[2]);
    }

    /// <summary>A second control: the squat patterns give different answers.</summary>
    [Fact]
    public async Task TheSquatPatterns_DoChangeTheOutcome()
    {
        var outcomes = new HashSet<string>();
        foreach (var squat in Enum.GetValues<Squat>())
        {
            Assert.True(outcomes.Add(await FinishWeekAsync(squat, Hold.None)));
        }
    }

    /// <summary>
    /// The holds are volume: three of them are three whole sets. They stay out of the failure share on both sides, so
    /// they neither add failures nor thin out the squat's.
    /// </summary>
    [Theory]
    [InlineData(Hold.Seconds)]
    [InlineData(Hold.Repetitions)]
    public async Task Holds_AreWholeSetsOfVolume_AndNoEvidenceOfEffort(Hold hold)
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.Heavy, hold);

        await using var db = database.NewContext();
        var response = (await new VolumeLandmarkService(db)
            .GetWeeklyResponsesAsync(database.UserId, seed.Week, CancellationToken.None))[seed.Quads];

        Assert.Equal(8m, response.RawSets);
        Assert.Equal(8m, response.PerformedSets);
        Assert.Equal(4m, response.HoldSets);
        Assert.Equal(0.5m, response.FailureShare);
    }

    /// <summary>
    /// The holds say nothing about effort or strength, but they are volume, so they decide which volume the squat's
    /// evidence is about: four squats a week are below the target of five, and with four holds beside them the same flat
    /// squat says that the target was not enough.
    /// </summary>
    [Theory]
    [InlineData(Hold.None, 5)]
    [InlineData(Hold.Seconds, 6)]
    public async Task HoldsCountTowardTheVolumeAWeekIsJudgedAt(Hold hold, int expectedMav)
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, hold);

        await CompleteAsync(database, seed.Session);

        await using var db = database.NewContext();
        Assert.Equal(expectedMav, (await new VolumeLandmarkService(db)
            .GetEffectiveAsync(database.UserId, seed.Mesocycle, CancellationToken.None))[seed.Quads].Mav);
    }

    /// <summary>A muscle trained only by holds has no strength to compare and no failure to read, so its limits stay.</summary>
    [Theory]
    [InlineData(Hold.Seconds)]
    [InlineData(Hold.Repetitions)]
    public async Task TheLimitsOfAMuscleTrainedOnlyByHolds_DoNotMove(Hold hold)
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, hold, holdTrainsAbs: true);

        await CompleteAsync(database, seed.Session);

        await using var db = database.NewContext();
        var limits = (await new VolumeLandmarkService(db)
            .GetEffectiveAsync(database.UserId, seed.Mesocycle, CancellationToken.None))[seed.Abs];
        Assert.Equal((limits.SeedMev, limits.SeedMav, limits.SeedMrv), (limits.Mev, limits.Mav, limits.Mrv));
        Assert.All(await db.TrainingWeeks.Where(week => week.WeekNumber <= CurrentWeek).ToListAsync(), week =>
            Assert.NotNull(week.VolumeAdaptedAt));
    }

    /// <summary>A week of nothing but holds has nothing to score fatigue from, the same as a week without a set.</summary>
    [Fact]
    public async Task AWeekOfHoldsOnly_IsNotScoredForFatigue()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, squat: null, Hold.Seconds);

        await CompleteAsync(database, seed.Session);

        await using var db = database.NewContext();
        Assert.Equal(0m, (await db.TrainingWeeks.SingleAsync(week => week.Id == seed.Week)).FatigueScore ?? 0m);
        Assert.False((await db.TrainingWeeks.SingleAsync(week => week.WeekNumber == CurrentWeek + 1)).IsDeload);
    }

    // ---- the load that is carried over -----------------------------------------------------

    /// <summary>No estimate and no step: next week gets the heaviest load the lifter used.</summary>
    [Fact]
    public async Task FinishingAWorkout_CarriesTheHeaviestLoad_AndWritesNoMaximum()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, Hold.Seconds);

        var summary = (await CompleteAsync(database, seed.Session)).Exercises.Single(exercise => exercise.ExerciseId == seed.HoldExercise);

        Assert.True(summary.IsTimed);
        Assert.Equal((4, 12.5m, 12.5m), (summary.SetCount, summary.UsedWeightKg, summary.NextWeightKg));
        Assert.Equal(((decimal?)null, false, false), (summary.E1Rm, summary.IsPr, summary.WeightIncreased));

        await using var db = database.NewContext();
        Assert.False(await db.OneRepMaxRecords.AnyAsync(record => record.ExerciseId == seed.HoldExercise));
        Assert.Equal(12.5m, (await HoldPlanAsync(db, seed, CurrentWeek + 1)).TargetWeightKg);
    }

    [Fact]
    public async Task AHoldThatWasNotDone_KeepsThePlannedLoad()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, Hold.Seconds);
        await using (var db = database.NewContext())
        {
            await db.SetLogs.Where(set => set.ExercisePlan.ExerciseId == seed.HoldExercise
                                          && set.ExercisePlan.WorkoutSessionId == seed.Session).ExecuteDeleteAsync();
        }

        await CompleteAsync(database, seed.Session);

        await using var read = database.NewContext();
        Assert.Equal(20m, (await HoldPlanAsync(read, seed, CurrentWeek + 1)).TargetWeightKg);
    }

    /// <summary>
    /// Sets entered by mistake and deleted in a correction take their load back: the plan had none, so nothing is left to carry.
    /// </summary>
    [Fact]
    public async Task ACorrectionThatDeletesTheSets_TakesTheirLoadBack()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, Hold.Seconds);
        await using (var db = database.NewContext())
        {
            await db.ExercisePlans.Where(plan => plan.ExerciseId == seed.HoldExercise)
                .ExecuteUpdateAsync(set => set.SetProperty(plan => plan.TargetWeightKg, (decimal?)null));
        }

        await CompleteAsync(database, seed.Session);
        await using (var db = database.NewContext())
        {
            Assert.Equal(12.5m, (await HoldPlanAsync(db, seed, CurrentWeek + 1)).TargetWeightKg);
            await db.SetLogs.Where(set => set.ExercisePlan.ExerciseId == seed.HoldExercise
                                          && set.ExercisePlan.WorkoutSessionId == seed.Session).ExecuteDeleteAsync();
            await db.WorkoutSessions.Where(session => session.Id == seed.Session)
                .ExecuteUpdateAsync(set => set.SetProperty(session => session.RevisionPending, true));
        }

        await using (var db = database.NewContext())
        {
            await SessionCompletionTests.NewRevisionService(db).ReviseAsync(database.UserId, seed.Session, CancellationToken.None);
        }

        await using var read = database.NewContext();
        Assert.Null((await HoldPlanAsync(read, seed, CurrentWeek + 1)).TargetWeightKg);
    }

    /// <summary>The load typed for "12 reps of plank" belonged to another prescription.</summary>
    [Fact]
    public async Task ALoadLoggedInRepetitions_IsNotCarriedIntoSeconds()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, Hold.Repetitions);

        await CompleteAsync(database, seed.Session);

        await using var db = database.NewContext();
        var next = await HoldPlanAsync(db, seed, CurrentWeek + 1);
        Assert.Null(next.TargetWeightKg);
        Assert.Null((await ReadPlanAsync(database, next.WorkoutSessionId, seed.HoldExercise)).TargetWeightKg);
    }

    /// <summary>A deload keeps the training load, and a lifter who went lighter in it was resting.</summary>
    [Fact]
    public async Task AfterADeload_ThePlannedLoadComesFirst()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, Hold.Seconds);
        await using (var db = database.NewContext())
        {
            await db.TrainingWeeks.Where(week => week.Id == seed.Week)
                .ExecuteUpdateAsync(setters => setters.SetProperty(week => week.IsDeload, true));
        }

        await CompleteAsync(database, seed.Session);

        await using var read = database.NewContext();
        var next = await HoldPlanAsync(read, seed, CurrentWeek + 1);
        Assert.Equal(20m, next.TargetWeightKg);

        // The same rule when the next week could not keep the load and the one after it reads it.
        next.TargetWeightKg = null;
        next.WorkoutSession.Status = SessionStatus.Skipped;
        await read.SaveChangesAsync();
        var later = (await HoldPlanAsync(read, seed, CurrentWeek + 2)).WorkoutSessionId;
        Assert.Equal(20m, (await ReadPlanAsync(database, later, seed.HoldExercise)).TargetWeightKg);
    }

    /// <summary>
    /// A deload whose load was only read from an earlier week has nothing stored. A lighter hold in it is still rest, so
    /// the week after gets the load of the last training week, whether the deload is finished or only started. With no
    /// training week behind it, the load of the deload is the only one there is.
    /// </summary>
    [Theory]
    [InlineData(true, true, 22.5)]
    [InlineData(false, true, 22.5)]
    [InlineData(true, false, 5.0)]
    public async Task ALighterHold_InADeloadWithoutAStoredLoad_DoesNotBecomeTheTrainingLoad(
        bool finished, bool trainedBefore, double expectedKg)
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, Hold.Seconds);
        await using (var db = database.NewContext())
        {
            var deload = await db.ExercisePlans.Include(plan => plan.SetLogs).Include(plan => plan.WorkoutSession.TrainingWeek)
                .SingleAsync(plan => plan.ExerciseId == seed.HoldExercise && plan.WorkoutSessionId == seed.Session);
            deload.TargetWeightKg = null;
            deload.WorkoutSession.TrainingWeek.IsDeload = true;
            foreach (var set in deload.SetLogs)
            {
                set.WeightKg = 5m;
            }

            if (!trainedBefore)
            {
                db.ExercisePlans.RemoveRange(db.ExercisePlans.Where(plan =>
                    plan.ExerciseId == seed.HoldExercise && plan.WorkoutSession.TrainingWeek.WeekNumber < CurrentWeek));
            }

            await db.SaveChangesAsync();
        }

        if (finished)
        {
            await CompleteAsync(database, seed.Session);
        }

        await using var read = database.NewContext();
        var next = await HoldPlanAsync(read, seed, CurrentWeek + 1);
        Assert.Null(next.TargetWeightKg);
        Assert.Equal((decimal)expectedKg, (await ReadPlanAsync(database, next.WorkoutSessionId, seed.HoldExercise)).TargetWeightKg);
    }

    /// <summary>The load is read inside one block: a day of an older block with the same name says nothing about this one.</summary>
    [Fact]
    public async Task ALoadOfAnOlderBlock_IsNotCarried()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, Hold.Seconds);
        await using var db = database.NewContext();
        db.ExercisePlans.RemoveRange(db.ExercisePlans.Where(plan =>
            plan.ExerciseId == seed.HoldExercise && plan.WorkoutSession.TrainingWeek.WeekNumber <= CurrentWeek));
        db.Mesocycles.Add(new Mesocycle
        {
            Id = Guid.NewGuid(), UserId = database.UserId, Name = "Older", DurationWeeks = 4,
            StartDate = new DateTime(2026, 9, 7, 0, 0, 0, DateTimeKind.Utc),
            Weeks =
            [
                new TrainingWeek
                {
                    Id = Guid.NewGuid(), WeekNumber = 1,
                    Sessions =
                    [
                        new WorkoutSession
                        {
                            Id = Guid.NewGuid(), DayLabel = "A", Status = SessionStatus.Completed,
                            ExercisePlans =
                            [
                                new ExercisePlan
                                {
                                    Id = Guid.NewGuid(), ExerciseId = seed.HoldExercise, Order = 1, TargetSets = 3,
                                    PrescribedSets = 3, SecondsMin = 30, SecondsMax = 60, TargetWeightKg = 99m
                                }
                            ]
                        }
                    ]
                }
            ]
        });
        await db.SaveChangesAsync();

        var session = await db.ExercisePlans
            .Where(plan => plan.ExerciseId == seed.HoldExercise
                           && plan.WorkoutSession.TrainingWeek.WeekNumber == CurrentWeek + 1)
            .Select(plan => plan.WorkoutSessionId)
            .SingleAsync();

        Assert.Null((await ReadPlanAsync(database, session, seed.HoldExercise)).TargetWeightKg);
    }

    /// <summary>
    /// The load is written into the next week of the day only. When that week is skipped, the one after it still shows
    /// the load the lifter used, computed on read and marked as carried.
    /// </summary>
    [Fact]
    public async Task AfterASkippedWeek_TheLoadIsStillThere()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, Hold.Seconds);
        await CompleteAsync(database, seed.Session);
        await using var db = database.NewContext();
        await db.WorkoutSessions.Where(session => session.TrainingWeek.WeekNumber == CurrentWeek + 1)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.Status, SessionStatus.Skipped));

        var stored = await HoldPlanAsync(db, seed, CurrentWeek + 2);
        var shown = await ReadPlanAsync(database, stored.WorkoutSessionId, seed.HoldExercise);

        Assert.Null(stored.TargetWeightKg);
        Assert.Equal((12.5m, true, true), (shown.TargetWeightKg, shown.TargetWeightIsEstimate, shown.TargetWeightIsCarried));
    }

    /// <summary>
    /// Of the earlier weeks the nearest one with a load decides, and only the same day of the block counts: the lifter may
    /// hold a different load on another day.
    /// </summary>
    [Fact]
    public async Task TheCarriedLoad_ComesFromTheNearestEarlierWeek_OfTheSameDay()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, Hold.Seconds);
        await CompleteAsync(database, seed.Session);
        await using var db = database.NewContext();
        var next = await HoldPlanAsync(db, seed, CurrentWeek + 1);
        next.TargetWeightKg = 20m;
        next.WorkoutSession.Status = SessionStatus.Skipped;
        var nearer = await HoldPlanAsync(db, seed, CurrentWeek + 2);
        db.WorkoutSessions.Add(new WorkoutSession
        {
            Id = Guid.NewGuid(),
            TrainingWeekId = nearer.WorkoutSession.TrainingWeekId,
            DayLabel = "Another day",
            Date = nearer.WorkoutSession.Date,
            Status = SessionStatus.Skipped,
            ExercisePlans =
            [
                new ExercisePlan
                {
                    Id = Guid.NewGuid(), ExerciseId = seed.HoldExercise, Order = 1, TargetSets = 3, PrescribedSets = 3,
                    SecondsMin = 30, SecondsMax = 60, TargetWeightKg = 99m
                }
            ]
        });
        await db.SaveChangesAsync();

        var session = (await HoldPlanAsync(db, seed, CurrentWeek + 3)).WorkoutSessionId;

        Assert.Equal(20m, (await ReadPlanAsync(database, session, seed.HoldExercise)).TargetWeightKg);
    }

    /// <summary>
    /// A swap keeps the seconds and the sets and leaves the load to the lifter. For one workout only, the exercise of
    /// the block comes back with the load it had, and the week after gets the load last held, not the substitute's.
    /// </summary>
    [Fact]
    public async Task ASwapForAnotherHold_KeepsTheSeconds_AndTheBlockExerciseKeepsItsLoad()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, Hold.Seconds);
        var other = database.AddExercise("Other hold", ExerciseType.Timed, "Machine");
        await CompleteAsync(database, seed.Session);
        await using var db = database.NewContext();
        db.ExerciseMuscles.Add(new ExerciseMuscle { ExerciseId = other, MuscleGroupId = seed.Quads, Contribution = 1m });
        await db.SaveChangesAsync();
        var plan = await HoldPlanAsync(db, seed, CurrentWeek + 1);
        plan.WorkoutSession.Status = SessionStatus.InProgress;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var swaps = new ExerciseSubstitutionService(
            db, new WeeklySetPlanner(db, new VolumeLandmarkService(db), new WeeklyVolumeTargetResolver(db)));

        await swaps.SubstituteAsync(database.UserId, plan.Id, other, thisSessionOnly: true);

        var swapped = await db.ExercisePlans.AsNoTracking().SingleAsync(row => row.Id == plan.Id);
        Assert.Equal((other, 30, 60, plan.TargetSets), (swapped.ExerciseId, swapped.SecondsMin, swapped.SecondsMax, swapped.TargetSets));
        Assert.Null((await ReadPlanAsync(database, plan.WorkoutSessionId, other)).TargetWeightKg);
        var after = (await HoldPlanAsync(db, seed, CurrentWeek + 2)).WorkoutSessionId;
        Assert.Equal(12.5m, (await ReadPlanAsync(database, after, seed.HoldExercise)).TargetWeightKg);

        db.ChangeTracker.Clear();
        await swaps.SubstituteAsync(database.UserId, plan.Id, seed.HoldExercise);

        var back = await db.ExercisePlans.AsNoTracking().SingleAsync(row => row.Id == plan.Id);
        Assert.Equal((seed.HoldExercise, 12.5m, 30), (back.ExerciseId, back.TargetWeightKg, back.SecondsMin));
    }

    /// <summary>The card gives advice on progress only in a week that asks for more than the last one.</summary>
    [Theory]
    [InlineData(Goal.Hypertrophy, CurrentWeek, true)]
    [InlineData(Goal.Hypertrophy, 6, false)]
    [InlineData(Goal.Maintenance, CurrentWeek, false)]
    public async Task ASessionSaysWhetherItAsksForMore(Goal goal, int weekNumber, bool expected)
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, Hold.Seconds);
        await using var db = database.NewContext();
        await db.Mesocycles.ExecuteUpdateAsync(setters => setters.SetProperty(block => block.Goal, goal));

        var session = (await HoldPlanAsync(db, seed, weekNumber)).WorkoutSessionId;

        Assert.Equal(expected, (await SessionCompletionTests.NewService(db)
            .GetByIdAsync(database.UserId, session, CancellationToken.None)).AsksForMore);
    }

    // ---- deload ----------------------------------------------------------------------------

    /// <summary>
    /// A deload pulled forward by fatigue halves the sets of a hold and leaves its seconds and load, and the planned
    /// deload it releases gets the sets of the week that was given up.
    /// </summary>
    [Fact]
    public async Task ADeload_HalvesTheSetsOfAHold_AndNothingElse()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.Heavy, Hold.Seconds);

        await CompleteAsync(database, seed.Session);

        await using var db = database.NewContext();
        var deload = await HoldPlanAsync(db, seed, CurrentWeek + 1);
        var released = await HoldPlanAsync(db, seed, 6);

        Assert.True(deload.WorkoutSession.TrainingWeek.IsAutoDeload);
        Assert.False(released.WorkoutSession.TrainingWeek.IsDeload);
        Assert.Equal((Periodization.DeloadSets(BaseSets), 12.5m), (deload.TargetSets, deload.TargetWeightKg));
        Assert.Equal(
            Periodization.ForTimedWeek(Model, Level, CurrentWeek + 1, BaseSets).Sets,
            released.TargetSets);
        Assert.All([deload, released], plan => Assert.Equal(
            (30, 60, 0, 0, 0, plan.TargetSets),
            (plan.SecondsMin, plan.SecondsMax, plan.RepRangeMin, plan.RepRangeMax, plan.TargetRir, plan.PrescribedSets)));
    }

    // ---- logging ---------------------------------------------------------------------------

    /// <summary>The plan decides the unit, whichever the exercise is done in today.</summary>
    [Theory]
    [InlineData(Hold.Seconds, 0, 45, 0, false, true)]
    [InlineData(Hold.Seconds, 0, 600, 0, false, true)]
    [InlineData(Hold.Seconds, 0, 601, 0, false, false)]
    [InlineData(Hold.Seconds, 0, 0, 0, false, false)]
    [InlineData(Hold.Seconds, 10, null, 0, false, false)]
    [InlineData(Hold.Seconds, 10, 45, 0, false, false)]
    [InlineData(Hold.Seconds, 0, 45, 2, false, false)]
    [InlineData(Hold.Seconds, 0, 45, 0, true, false)]
    [InlineData(Hold.Repetitions, 10, null, 2, false, true)]
    [InlineData(Hold.Repetitions, 0, null, 2, false, false)]
    [InlineData(Hold.Repetitions, 0, 45, 0, false, false)]
    [InlineData(Hold.Repetitions, 10, 45, 2, false, false)]
    public async Task ASet_IsAcceptedOnlyInTheUnitOfItsPlan(Hold plan, int reps, int? seconds, int rir, bool failure, bool accepted)
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, plan);
        await using var db = database.NewContext();
        var planId = (await HoldPlanAsync(db, seed, CurrentWeek)).Id;
        var storedId = await db.SetLogs.Where(set => set.ExercisePlanId == planId).Select(set => set.Id).FirstAsync();
        var service = new SetLogService(db);
        var add = () => service.AddSetAsync(database.UserId, planId, new AddSetLogRequest
        {
            WeightKg = 5m, Reps = reps, Seconds = seconds, Rir = rir, IsFailure = failure
        });
        var update = () => service.UpdateSetAsync(database.UserId, storedId, new UpdateSetLogRequest
        {
            WeightKg = 5m, Reps = reps, Seconds = seconds, Rir = rir, IsFailure = failure
        });

        if (!accepted)
        {
            Assert.Equal(TrainingLogErrorType.Validation, (await Assert.ThrowsAsync<TrainingLogException>(add)).ErrorType);
            Assert.Equal(TrainingLogErrorType.Validation, (await Assert.ThrowsAsync<TrainingLogException>(update)).ErrorType);
            return;
        }

        foreach (var set in new[] { await add(), await update() })
        {
            Assert.Equal((reps, seconds, rir, false), (set.Reps, set.Seconds, set.Rir, set.IsFailure));
        }
    }

    /// <summary>A row in both units, or in neither, would be read as zero by one rule or another.</summary>
    [Theory]
    [InlineData(10, 45, 0, false)]
    [InlineData(0, null, 0, false)]
    [InlineData(0, 45, 2, false)]
    [InlineData(0, 45, 0, true)]
    [InlineData(0, 601, 0, false)]
    public async Task TheDatabase_RefusesASetInBothUnitsOrInNeither(int reps, int? seconds, int rir, bool failure)
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, Hold.Seconds);
        await using var db = database.NewContext();
        db.SetLogs.Add(new SetLog
        {
            Id = Guid.NewGuid(),
            ExercisePlanId = (await HoldPlanAsync(db, seed, CurrentWeek)).Id,
            SetNumber = 9,
            Reps = reps,
            Seconds = seconds,
            Rir = rir,
            IsFailure = failure,
            PerformedAt = DateTime.UtcNow
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Theory]
    [InlineData(30, null, 0, 0)]
    [InlineData(null, 60, 8, 0)]
    [InlineData(60, 30, 0, 0)]
    [InlineData(30, 60, 8, 0)]
    [InlineData(30, 60, 0, 2)]
    [InlineData(null, null, 0, 0)]
    public async Task TheDatabase_RefusesAPlanInBothUnitsOrInNeither(int? secondsMin, int? secondsMax, int reps, int rir)
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, Hold.Seconds);
        await using var db = database.NewContext();
        var plan = await HoldPlanAsync(db, seed, CurrentWeek);
        (plan.SecondsMin, plan.SecondsMax, plan.RepRangeMin, plan.TargetRir) = (secondsMin, secondsMax, reps, rir);

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Theory]
    [InlineData(30, null, 0)]
    [InlineData(60, 30, 0)]
    [InlineData(30, 60, 8)]
    [InlineData(null, null, 0)]
    public async Task TheDatabase_RefusesATemplateRowInBothUnitsOrInNeither(int? secondsMin, int? secondsMax, int reps)
    {
        using var database = new SqliteDatabase();
        await SaveTemplateAsync(database, Item(database.AddExercise("Plank", ExerciseType.Timed, "Bodyweight"), 0, 0, 30, 60));
        await using var db = database.NewContext();
        var row = await db.UserWorkoutTemplateExercises.SingleAsync();
        (row.SecondsMin, row.SecondsMax, row.RepRangeMin) = (secondsMin, secondsMax, reps);

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    // ---- what the screens read -------------------------------------------------------------

    /// <summary>
    /// A plan in seconds is shown the last sets in seconds and no repetitions to aim at; with only repetitions in the
    /// past there is no last time to show.
    /// </summary>
    [Theory]
    [InlineData(Hold.Seconds, true)]
    [InlineData(Hold.Repetitions, false)]
    public async Task LastTime_IsReadInTheUnitOfThePlan(Hold earlier, bool shown)
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, earlier);
        await CompleteAsync(database, seed.Session);

        await using var db = database.NewContext();
        var next = (await HoldPlanAsync(db, seed, CurrentWeek + 1)).WorkoutSessionId;
        var plan = (await SessionCompletionTests.NewService(db).GetByIdAsync(database.UserId, next, CancellationToken.None))
            .ExercisePlans.Single(candidate => candidate.ExerciseId == seed.HoldExercise);

        Assert.Equal((30, 60, "Timed"), (plan.SecondsMin, plan.SecondsMax, plan.ExerciseType));
        Assert.Equal(shown, plan.LastPerformance is not null);
        Assert.Null(plan.LastPerformance?.TargetReps);
        Assert.All(plan.LastPerformance?.Sets ?? [], set => Assert.Equal((45, 0), (set.Seconds, set.Reps)));
    }

    /// <summary>Maxima from before the exercise was done for time stay in the database, and no screen or plan reads them.</summary>
    [Fact]
    public async Task OldMaximaOfAHold_AreNeitherShownNorUsed()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, Squat.OnPlan, Hold.Seconds);
        var recordId = await AddMaximumAsync(database, seed.HoldExercise, 50m);

        await using var db = database.NewContext();
        var maxima = new OneRepMaxService(db);
        var analytics = new AnalyticsService(db);

        Assert.DoesNotContain(await maxima.GetCurrentAsync(database.UserId), dto => dto.ExerciseId == seed.HoldExercise);
        Assert.Empty(await analytics.GetE1rmTrendAsync(database.UserId, seed.HoldExercise));
        Assert.Equal(
            [seed.SquatExercise],
            (await analytics.GetPersonalRecordsAsync(database.UserId)).Select(record => record.ExerciseId));

        await db.ExercisePlans.Where(plan => plan.ExerciseId == seed.HoldExercise)
            .ExecuteUpdateAsync(setters => setters.SetProperty(plan => plan.TargetWeightKg, (decimal?)null));
        var waiting = (await HoldPlanAsync(db, seed, CurrentWeek + 1)).WorkoutSessionId;
        var shown = (await SessionCompletionTests.NewService(db).GetByIdAsync(database.UserId, waiting, CancellationToken.None))
            .ExercisePlans.Single(plan => plan.ExerciseId == seed.HoldExercise);
        // The load shown is the one last held, not one derived from the 50 kg on file.
        Assert.Equal((12.5m, true), (shown.TargetWeightKg, shown.TargetWeightIsCarried));

        // Deleting one recomputes the week-one loads of its exercise, and a hold has none to recompute.
        await db.WorkoutSessions.Where(session => session.TrainingWeek.WeekNumber == 1)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.Status, SessionStatus.Planned));
        await db.SetLogs.ExecuteDeleteAsync();
        await db.ExercisePlans.Where(plan => plan.ExerciseId == seed.HoldExercise)
            .ExecuteUpdateAsync(setters => setters.SetProperty(plan => plan.TargetWeightKg, 20m));
        await maxima.DeleteAsync(database.UserId, recordId);
        await using var read = database.NewContext();
        Assert.Equal(20m, (await HoldPlanAsync(read, seed, 1)).TargetWeightKg);
    }

    [Fact]
    public async Task AMaximumOfAHold_CannotBeTypedNorTested()
    {
        using var database = new SqliteDatabase();
        var plank = database.AddExercise("Plank", ExerciseType.Timed, "Bodyweight");
        await using var db = database.NewContext();
        var service = new OneRepMaxService(db);

        var typed = await Assert.ThrowsAsync<TrainingLogException>(() => service.AddManualAsync(
            database.UserId, new CreateOneRepMaxRequest { ExerciseId = plank, ValueKg = 50m }));
        var tested = await Assert.ThrowsAsync<TrainingLogException>(() => service.AddFromSetAsync(
            database.UserId, new CreateOneRepMaxFromSetRequest { ExerciseId = plank, WeightKg = 40m, Reps = 5, Rir = 0 }));

        Assert.Equal((TrainingLogErrorType.Validation, TrainingLogErrorType.Validation), (typed.ErrorType, tested.ErrorType));
        Assert.False(await db.OneRepMaxRecords.AnyAsync());
    }

    /// <summary>The block summary counts the holds as sets, and as nothing else.</summary>
    [Theory]
    [InlineData(Hold.Seconds)]
    [InlineData(Hold.Repetitions)]
    public async Task TheBlockSummary_CountsHoldsAsSets_AndComparesOnlyTheRest(Hold hold)
    {
        var plain = await SummaryAsync(Hold.None);
        var held = await SummaryAsync(hold);

        Assert.Equal(plain.SetCount + 12, held.SetCount);
        Assert.Equal(plain.NotComparable, held.NotComparable);
        Assert.Equal(plain.Exercises.Select(exercise => exercise.Exercise), held.Exercises.Select(exercise => exercise.Exercise));
        Assert.Equal(plain.Records.Select(record => record.Exercise), held.Records.Select(record => record.Exercise));

        static async Task<Application.DTOs.Analytics.BlockSummaryDto> SummaryAsync(Hold hold)
        {
            using var database = new SqliteDatabase();
            var seed = await SeedAsync(database, Squat.OnPlan, hold);
            if (hold != Hold.None)
            {
                await AddMaximumAsync(database, seed.HoldExercise, 1m);
            }

            await CompleteAsync(database, seed.Session);
            await using var db = database.NewContext();
            return await new AnalyticsService(db).GetBlockSummaryAsync(database.UserId, seed.Mesocycle);
        }
    }

    // ---- templates and generation ----------------------------------------------------------

    /// <summary>The template carries the lifter's seconds into every week; the model moves only the sets.</summary>
    [Fact]
    public async Task ABlockFromTheLiftersTemplate_CarriesTheirSeconds_AndNoLoadFromAnOldMaximum()
    {
        using var database = new SqliteDatabase();
        var plank = database.AddExercise("Plank", ExerciseType.Timed, "Bodyweight");
        await AddMaximumAsync(database, plank, 50m);
        var template = await SaveTemplateAsync(database, Item(plank, 0, 0, 20, 40));

        MesocycleDto block;
        await using (var db = database.NewContext())
        {
            block = await NewGenerator(db).GenerateAsync(
                database.UserId,
                new GenerateMesocycleRequest
                {
                    Name = "Blok",
                    TemplateKey = template.Key,
                    Goal = Goal.Hypertrophy,
                    PeriodizationModel = Model,
                    SetAllocation = SetAllocation.TargetVolume,
                    StartDate = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc)
                });
        }

        await using var read = database.NewContext();
        var stored = await new MesocycleService(read).GetByIdAsync(database.UserId, block.Id);
        foreach (var source in new[] { block, stored })
        {
            Assert.All(source.Weeks, week =>
            {
                var plan = Assert.Single(Assert.Single(week.Sessions).ExercisePlans);
                Assert.Equal((20, 40, "Timed"), (plan.SecondsMin, plan.SecondsMax, plan.ExerciseType));
                Assert.Equal((0, 0, 0, (decimal?)null), (plan.RepRangeMin, plan.RepRangeMax, plan.TargetRir, plan.TargetWeightKg));
                Assert.Equal(Periodization.ForTimedWeek(Model, Level, week.WeekNumber, 3).Sets, plan.PrescribedSets);
            });
        }
    }

    /// <summary>The sets of a hold are balanced to the week's volume like any other: seven sets of abs for a target of seven.</summary>
    [Theory]
    [InlineData(SetAllocation.FollowTemplate, 3)]
    [InlineData(SetAllocation.TargetVolume, 5)]
    public async Task TheSetsOfAHold_AreBalancedToTheWeeklyVolume(SetAllocation allocation, int expectedSets)
    {
        using var database = new SqliteDatabase();
        var abs = Guid.NewGuid();
        var plank = database.AddExercise("Plank", ExerciseType.Timed, "Bodyweight");
        await using (var db = database.NewContext())
        {
            db.MuscleGroups.Add(new MuscleGroup { Id = abs, Name = "Abs" });
            db.VolumeLandmarks.Add(new VolumeLandmark { Id = Guid.NewGuid(), MuscleGroupId = abs, Mev = 2, Mav = 7, Mrv = 12 });
            db.ExerciseMuscles.Add(new ExerciseMuscle { ExerciseId = plank, MuscleGroupId = abs, Contribution = 1m });
            await db.SaveChangesAsync();
        }

        var template = await SaveTemplateAsync(database, Item(plank, 0, 0, 30, 60));
        await using var generating = database.NewContext();
        var block = await NewGenerator(generating).GenerateAsync(database.UserId, new GenerateMesocycleRequest
        {
            Name = "Blok",
            TemplateKey = template.Key,
            Goal = Goal.Hypertrophy,
            PeriodizationModel = PeriodizationModel.Flat,
            SetAllocation = allocation,
            StartDate = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc)
        });

        var plan = block.Weeks.Single(week => week.WeekNumber == 1).Sessions.Single().ExercisePlans.Single();
        Assert.Equal((3, expectedSets), (plan.PrescribedSets, plan.TargetSets));
    }

    [Theory]
    [InlineData(ExerciseType.Timed, 0, 0, 20, 40, true)]
    [InlineData(ExerciseType.Timed, 0, 0, 40, 20, false)]
    [InlineData(ExerciseType.Timed, 0, 0, 20, null, false)]
    [InlineData(ExerciseType.Timed, 8, 12, null, null, false)]
    [InlineData(ExerciseType.Timed, 8, 12, 20, 40, false)]
    [InlineData(ExerciseType.Isolation, 8, 12, null, null, true)]
    [InlineData(ExerciseType.Isolation, 0, 0, 20, 40, false)]
    [InlineData(ExerciseType.Isolation, 8, 12, 20, 40, false)]
    [InlineData(ExerciseType.Isolation, 0, 12, null, null, false)]
    public async Task ATemplate_TakesTheUnitOfTheExercise(ExerciseType type, int min, int max, int? from, int? to, bool accepted)
    {
        using var database = new SqliteDatabase();
        var exercise = database.AddExercise("Vežba", type, "Cable");

        if (!accepted)
        {
            await Assert.ThrowsAsync<MesocycleGenerationException>(() => SaveTemplateAsync(database, Item(exercise, min, max, from, to)));
            return;
        }

        var saved = (await SaveTemplateAsync(database, Item(exercise, min, max, from, to))).Days.Single().Exercises.Single();
        Assert.Equal((min, max, from, to), (saved.RepRangeMin, saved.RepRangeMax, saved.SecondsMin, saved.SecondsMax));
    }

    [Fact]
    public async Task TheLifterCanMakeAnExerciseDoneForTime()
    {
        using var database = new SqliteDatabase();
        await using var db = database.NewContext();
        db.MuscleGroups.Add(new MuscleGroup { Id = Guid.NewGuid(), Name = "Abs" });
        await db.SaveChangesAsync();

        var made = await new ExerciseService(db, new WeeklySetPlanner(
            db, new VolumeLandmarkService(db), new WeeklyVolumeTargetResolver(db))).CreateCustomAsync(
            database.UserId,
            new CreateExerciseRequest
            {
                Name = "Hollow hold",
                Type = "Timed",
                Equipment = "Bodyweight",
                Muscles = [new MuscleContributionDto { MuscleGroup = "Abs", Contribution = 1m }]
            });

        Assert.Equal("Timed", made.Type);
    }

    // ---- setup -----------------------------------------------------------------------------

    private static SaveCustomTemplateExerciseDto Item(Guid exerciseId, int min, int max, int? from, int? to) => new()
    {
        ExerciseId = exerciseId, Sets = 3, RepRangeMin = min, RepRangeMax = max, SecondsMin = from, SecondsMax = to
    };

    private static MesocycleGenerator NewGenerator(Infrastructure.Persistence.AppDbContext db) => new(
        db,
        new WeeklySetPlanner(db, new VolumeLandmarkService(db), new WeeklyVolumeTargetResolver(db)),
        new WorkoutTemplateResolver(db));

    private static async Task<ExercisePlanDto> ReadPlanAsync(SqliteDatabase database, Guid sessionId, Guid exerciseId)
    {
        await using var db = database.NewContext();
        return (await SessionCompletionTests.NewService(db).GetByIdAsync(database.UserId, sessionId, CancellationToken.None))
            .ExercisePlans.Single(plan => plan.ExerciseId == exerciseId);
    }

    private static async Task<CustomTemplateDto> SaveTemplateAsync(SqliteDatabase database, SaveCustomTemplateExerciseDto exercise)
    {
        await using var db = database.NewContext();
        return await new CustomTemplateService(db).CreateAsync(
            database.UserId,
            new SaveCustomTemplateRequest { Name = "Moj", Days = [new SaveCustomTemplateDayDto { Name = "A", Exercises = [exercise] }] });
    }

    private static async Task<Guid> AddMaximumAsync(SqliteDatabase database, Guid exerciseId, decimal valueKg)
    {
        await using var db = database.NewContext();
        var record = new OneRepMaxRecord
        {
            Id = Guid.NewGuid(),
            UserId = database.UserId,
            ExerciseId = exerciseId,
            ValueKg = valueKg,
            Source = OneRepMaxSource.Estimated,
            RecordedAt = DateTime.UtcNow.AddDays(-40)
        };
        db.OneRepMaxRecords.Add(record);
        await db.SaveChangesAsync();
        return record.Id;
    }

    private static Task<ExercisePlan> HoldPlanAsync(Infrastructure.Persistence.AppDbContext db, Seed seed, int weekNumber) =>
        db.ExercisePlans
            .Include(plan => plan.WorkoutSession.TrainingWeek)
            .SingleAsync(plan => plan.ExerciseId == seed.HoldExercise && plan.WorkoutSession.TrainingWeek.WeekNumber == weekNumber);

    private static async Task<CompleteSessionResultDto> CompleteAsync(SqliteDatabase database, Guid sessionId)
    {
        await using var db = database.NewContext();
        return await SessionCompletionTests.NewService(db).CompleteAsync(database.UserId, sessionId, null, CancellationToken.None);
    }

    /// <summary>Everything finishing the week decided from the squat, as text so a difference is readable.</summary>
    private static async Task<string> FinishWeekAsync(Squat squat, Hold hold, ExerciseType holdType = ExerciseType.Timed)
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, squat, hold, holdType: holdType);
        var summary = (await CompleteAsync(database, seed.Session)).Exercises.Single(exercise => exercise.ExerciseId == seed.SquatExercise);

        await using var db = database.NewContext();
        var response = (await new VolumeLandmarkService(db)
            .GetWeeklyResponsesAsync(database.UserId, seed.Week, CancellationToken.None))[seed.Quads];
        var weeks = await db.TrainingWeeks.OrderBy(week => week.WeekNumber)
            .Select(week => new { week.WeekNumber, week.IsDeload, week.IsAutoDeload, week.FatigueScore }).ToListAsync();
        var plans = await db.ExercisePlans.Where(plan => plan.ExerciseId == seed.SquatExercise)
            .OrderBy(plan => plan.WorkoutSession.TrainingWeek.WeekNumber)
            .Select(plan => new { plan.TargetSets, plan.RepRangeMin, plan.RepRangeMax, plan.TargetRir, plan.TargetWeightKg })
            .ToListAsync();
        var maxima = await db.OneRepMaxRecords.Select(record => record.ValueKg).ToListAsync();

        return string.Join(Environment.NewLine, new object?[]
        {
            $"{summary.E1Rm} {summary.IsPr} {summary.UsedWeightKg} {summary.NextWeightKg} {summary.LoadDropCause}",
            $"{response.AverageRirDeviation} {response.FailureShare}",
            string.Join("; ", weeks),
            string.Join("; ", plans),
            string.Join("; ", maxima)
        });
    }

    private sealed record Seed(
        Guid Mesocycle, Guid Week, Guid Session, Guid SquatExercise, Guid HoldExercise, Guid Quads, Guid Abs);

    /// <summary>
    /// A six-week block with one day a week: two weeks done, the third under way, the last a planned deload. The squat has
    /// four sets a week; the hold has four, each week lighter, and those in repetitions all went to failure.
    /// </summary>
    private static async Task<Seed> SeedAsync(SqliteDatabase database, Squat? squat, Hold hold, bool holdTrainsAbs = false, ExerciseType holdType = ExerciseType.Timed)
    {
        var quads = Guid.NewGuid();
        var abs = Guid.NewGuid();
        var squatId = Guid.NewGuid();
        var holdId = Guid.NewGuid();

        await using var db = database.NewContext();
        db.MuscleGroups.AddRange(new MuscleGroup { Id = quads, Name = "Quads" }, new MuscleGroup { Id = abs, Name = "Abs" });
        db.VolumeLandmarks.AddRange(
            new VolumeLandmark { Id = Guid.NewGuid(), MuscleGroupId = quads, Mev = 2, Mav = 5, Mrv = 8 },
            new VolumeLandmark { Id = Guid.NewGuid(), MuscleGroupId = abs, Mev = 2, Mav = 4, Mrv = 6 });
        db.Profiles.Add(new Profile
        {
            Id = Guid.NewGuid(), UserId = database.UserId, Age = 30, BodyweightKg = 80m, ExperienceLevel = Level
        });
        db.Exercises.AddRange(
            new Exercise
            {
                Id = squatId, Name = "Back Squat", Type = ExerciseType.Compound, Equipment = "Barbell", WeightStepKg = 2.5m,
                Muscles = [new ExerciseMuscle { MuscleGroupId = quads, Contribution = 1m }]
            },
            new Exercise
            {
                Id = holdId, Name = "Hold", Type = holdType, Equipment = "Machine", WeightStepKg = 2.5m,
                Muscles = [new ExerciseMuscle { MuscleGroupId = holdTrainsAbs ? abs : quads, Contribution = 1m }]
            });

        var mesocycle = new Mesocycle
        {
            Id = Guid.NewGuid(),
            UserId = database.UserId,
            Name = "Blok",
            Goal = Goal.Hypertrophy,
            PeriodizationModel = Model,
            SetAllocation = SetAllocation.FollowTemplate,
            ExperienceLevel = Level,
            StartDate = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc),
            DurationWeeks = 6,
            IsActive = true
        };

        for (var weekNumber = 1; weekNumber <= 6; weekNumber++)
        {
            var done = weekNumber < CurrentWeek;
            var waiting = weekNumber > CurrentWeek;
            var session = new WorkoutSession
            {
                Id = Guid.NewGuid(),
                DayLabel = "A",
                Status = done ? SessionStatus.Completed : waiting ? SessionStatus.Planned : SessionStatus.InProgress
            };

            if (squat is not null)
            {
                var plan = new ExercisePlan
                {
                    Id = Guid.NewGuid(), ExerciseId = squatId, Order = 1, TargetSets = 4, PrescribedSets = 4,
                    RepRangeMin = 8, RepRangeMax = 12, BaseRepRangeMin = 8, BaseRepRangeMax = 12, TargetRir = 1, TargetWeightKg = 100m
                };
                for (var number = 1; number <= 4 && !waiting; number++)
                {
                    var failed = squat == Squat.Heavy && weekNumber == CurrentWeek && number > 2;
                    plan.SetLogs.Add(new SetLog
                    {
                        Id = Guid.NewGuid(),
                        SetNumber = number,
                        WeightKg = squat == Squat.Weaker ? 105m - 5m * weekNumber : 100m,
                        Reps = failed ? 6 : 10,
                        Rir = failed || squat == Squat.Heavy && weekNumber == CurrentWeek ? 0 : squat == Squat.Easy ? 3 : 1,
                        IsFailure = failed,
                        PerformedAt = DateTime.UtcNow
                    });
                }

                session.ExercisePlans.Add(plan);
            }

            if (hold != Hold.None)
            {
                var inSeconds = hold == Hold.Seconds || waiting && holdType == ExerciseType.Timed;
                var sets = Periodization.ForTimedWeek(Model, Level, weekNumber, BaseSets).Sets;
                var plan = new ExercisePlan
                {
                    Id = Guid.NewGuid(), ExerciseId = holdId, Order = 2, TargetSets = sets, PrescribedSets = sets,
                    SecondsMin = inSeconds ? 30 : null,
                    SecondsMax = inSeconds ? 60 : null,
                    RepRangeMin = inSeconds ? 0 : 8,
                    RepRangeMax = inSeconds ? 0 : 12,
                    BaseRepRangeMin = inSeconds ? 0 : 8,
                    BaseRepRangeMax = inSeconds ? 0 : 12,
                    TargetRir = inSeconds ? 0 : 1,
                    TargetWeightKg = waiting ? null : 20m
                };
                for (var number = 1; number <= 4 && !waiting; number++)
                {
                    // The last set is the heaviest: 32.5, 22.5 and 12.5 kg over the three weeks.
                    plan.SetLogs.Add(new SetLog
                    {
                        Id = Guid.NewGuid(),
                        SetNumber = number,
                        WeightKg = 40m - 10m * weekNumber + (number == 4 ? 2.5m : 0m),
                        Reps = inSeconds ? 0 : 6,
                        Seconds = inSeconds ? 45 : null,
                        Rir = 0,
                        IsFailure = !inSeconds,
                        PerformedAt = DateTime.UtcNow
                    });
                }

                session.ExercisePlans.Add(plan);
            }

            mesocycle.Weeks.Add(new TrainingWeek
            {
                Id = Guid.NewGuid(),
                WeekNumber = weekNumber,
                IsDeload = weekNumber == 6,
                FatigueScore = done ? 0m : null,
                Sessions = { session }
            });
        }

        db.Mesocycles.Add(mesocycle);
        await db.SaveChangesAsync();
        var current = mesocycle.Weeks.Single(week => week.WeekNumber == CurrentWeek);
        return new Seed(mesocycle.Id, current.Id, current.Sessions.Single().Id, squatId, holdId, quads, abs);
    }

    /// <summary>Every squat pattern beside a hold in either unit.</summary>
    private sealed class CombinatorialBlocksAttribute : Xunit.Sdk.DataAttribute
    {
        public override IEnumerable<object[]> GetData(System.Reflection.MethodInfo testMethod) =>
            from squat in Enum.GetValues<Squat>()
            from hold in new[] { Hold.Seconds, Hold.Repetitions }
            select new object[] { squat, hold };
    }
}
