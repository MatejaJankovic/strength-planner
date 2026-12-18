using StrengthPlanner.Application.DTOs.Mesocycles;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Analytics;
using StrengthPlanner.Infrastructure.Mesocycles;
using StrengthPlanner.Infrastructure.TrainingLogs;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// "Prošli put" na kartici vežbe i cilj po seriji (izveštaj o testiranju): koje se serije čitaju kao
/// prošli put, i kada se iz njih pravi cilj.
/// </summary>
public class LastPerformanceTests
{
    private static readonly DateTime Monday = new(2026, 11, 9, 18, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task ThePlannedWorkout_ShowsLastTime_AndOneRepMoreInTheWeakestSet()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, block =>
        {
            block.Completed("Day A", Monday, (block.Bench, 80m, [10, 9, 8, 8]));
        });

        var last = (await ReadAsync(database, seed.Today)).Single(plan => plan.ExerciseId == seed.Bench).LastPerformance!;

        Assert.Equal([10, 9, 8, 8], last.Sets.Select(set => set.Reps));
        Assert.Equal(80m, last.CommonLoadKg);
        Assert.Equal([10, 9, 9, 8], last.TargetReps);
    }

    [Fact]
    public async Task LastTime_IsTheWorkoutLiftedMostRecently_NotTheOneThePlanDatedLater()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, block =>
        {
            // Dan B je planiran posle dana A, ali je odrađen pre njega.
            block.Completed("Day A", Monday.AddDays(3), (block.Bench, 82.5m, [9, 8, 8, 7]));
            block.Completed("Day B", Monday.AddDays(1), (block.Bench, 80m, [10, 9, 8, 8]));
        });

        var last = (await ReadAsync(database, seed.Today)).Single(plan => plan.ExerciseId == seed.Bench).LastPerformance!;

        Assert.Equal(82.5m, last.CommonLoadKg);
        Assert.Equal([9, 8, 8, 7], last.Sets.Select(set => set.Reps));
    }

    [Fact]
    public async Task SetsAtDifferentLoads_AreShown_ButGiveNoTargetPerSet()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, block =>
        {
            block.Completed("Day A", Monday, (block.Bench, 80m, [10]), (block.Bench, 82.5m, [8, 8]));
        });

        var last = (await ReadAsync(database, seed.Today)).Single(plan => plan.ExerciseId == seed.Bench).LastPerformance!;

        Assert.Equal(3, last.Sets.Count);
        Assert.Null(last.CommonLoadKg);
        Assert.Null(last.TargetReps);
    }

    [Fact]
    public async Task AWorkoutUnderWayElsewhere_IsNotLastTime_AndANeverDoneExerciseHasNone()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, block =>
        {
            block.Completed("Day A", Monday, (block.Bench, 80m, [10, 9, 8, 8]));
            block.InProgress("Day B", Monday.AddDays(2), (block.Bench, 90m, [5]));
        });

        var plans = await ReadAsync(database, seed.Today);

        Assert.Equal(80m, plans.Single(plan => plan.ExerciseId == seed.Bench).LastPerformance!.CommonLoadKg);
        Assert.Null(plans.Single(plan => plan.ExerciseId == seed.Curl).LastPerformance);
    }

    [Fact]
    public async Task AFinishedWorkout_HasNoLastTime_BecauseItCouldBeALaterOne()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, block =>
        {
            block.Completed("Day A", Monday, (block.Bench, 80m, [10, 9, 8, 8]));
        });

        var plans = await ReadAsync(database, seed.CompletedIds[0]);

        Assert.All(plans, plan => Assert.Null(plan.LastPerformance));
    }

    /// <summary>Pregled #182: današnja težina se računa iz istog dana, pa i „prošli put“ dolazi odande.</summary>
    [Fact]
    public async Task TheSameDay_ComesBeforeAnotherDayLiftedLater()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, block =>
        {
            block.Completed("Day A", Monday, (block.Bench, 80m, [10, 9, 8, 8]));
            block.Completed("Day C", Monday.AddDays(4), (block.Bench, 70m, [12, 12, 11]));
        });

        var last = (await ReadAsync(database, seed.Today)).Single(plan => plan.ExerciseId == seed.Bench).LastPerformance!;

        Assert.Equal(80m, last.CommonLoadKg);
    }

    /// <summary>
    /// Provera #182: imena dana se ponavljaju kroz šablone, pa „Day A“ iz bloka od pre osam meseci nije
    /// trening iz koga je izračunata današnja težina. Isti dan ima prednost samo u istom bloku.
    /// </summary>
    [Fact]
    public async Task TheSameDayOfAnOlderBlock_DoesNotBeatARecentLift()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, block =>
        {
            block.Completed("Day C", Monday, (block.Bench, 95m, [8, 8, 7, 7]));
        });

        await using (var db = database.NewContext())
        {
            var oldWeek = new TrainingWeek { Id = Guid.NewGuid(), WeekNumber = 1 };
            var oldDay = new WorkoutSession
            {
                Id = Guid.NewGuid(),
                DayLabel = "Day A",
                Status = SessionStatus.Completed,
                CompletedAt = Monday.AddDays(-240),
            };
            var oldPlan = Plan(seed.Bench, 1, 80m);
            for (var number = 1; number <= 4; number++)
            {
                oldPlan.SetLogs.Add(new SetLog
                {
                    Id = Guid.NewGuid(),
                    SetNumber = number,
                    WeightKg = 80m,
                    Reps = 10,
                    Rir = 2,
                    PerformedAt = Monday.AddDays(-240).AddMinutes(number),
                });
            }
            oldDay.ExercisePlans.Add(oldPlan);
            oldWeek.Sessions.Add(oldDay);
            db.Mesocycles.Add(new Mesocycle
            {
                Id = Guid.NewGuid(),
                UserId = database.UserId,
                Name = "Stari blok",
                Goal = Goal.Hypertrophy,
                ExperienceLevel = ExperienceLevel.Intermediate,
                StartDate = Monday.AddDays(-250).Date,
                IsActive = false,
                Weeks = [oldWeek]
            });
            await db.SaveChangesAsync();
        }

        var last = (await ReadAsync(database, seed.Today)).Single(plan => plan.ExerciseId == seed.Bench).LastPerformance!;

        Assert.Equal(95m, last.CommonLoadKg);
    }

    /// <summary>Pregled #182: deload je namerno lakši, a progresija nastavlja od poslednje trenažne nedelje.</summary>
    [Fact]
    public async Task ADeloadWeek_IsNotLastTime()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, block =>
        {
            block.Completed("Day A", Monday, (block.Bench, 80m, [10, 9, 8, 8]));
            block.CompletedInDeload("Day A", Monday.AddDays(14), (block.Bench, 72.5m, [10, 10]));
        });

        var last = (await ReadAsync(database, seed.Today)).Single(plan => plan.ExerciseId == seed.Bench).LastPerformance!;

        Assert.Equal(80m, last.CommonLoadKg);
        Assert.Equal([10, 9, 9, 8], last.TargetReps);
    }

    [Theory]
    [InlineData(Goal.Hypertrophy, true)]
    [InlineData(Goal.Maintenance, false)]
    public async Task InADeloadWeekOrAMaintenanceBlock_ThereIsNoTargetPerSet(Goal goal, bool todayIsDeload)
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(
            database,
            block => block.Completed("Day A", Monday, (block.Bench, 80m, [10, 9, 8, 8])),
            goal,
            todayIsDeload);

        var last = (await ReadAsync(database, seed.Today)).Single(plan => plan.ExerciseId == seed.Bench).LastPerformance!;

        Assert.Equal([10, 9, 8, 8], last.Sets.Select(set => set.Reps));
        Assert.Null(last.TargetReps);
    }

    /// <summary>
    /// Pregled #182: plafon koji servis zaista prosleđuje (StepAbsorption) nije imao test. Pregib od 8 kg
    /// na koraku od 2,5 kg ima cilj iznad 12, pa i cilj po seriji ide iznad vrha opsega.
    /// </summary>
    [Fact]
    public async Task ALightLoad_AimsAboveTheTopOfTheRange_LikeTheCard()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, block =>
        {
            block.Completed("Day A", Monday, (block.Curl, 8m, [12, 12, 12]));
        });

        var last = (await ReadAsync(database, seed.Today)).Single(plan => plan.ExerciseId == seed.Curl).LastPerformance!;

        Assert.Equal([13, 12, 12], last.TargetReps);
    }

    /// <summary>Pregled #182: serija do otkaza se čita na ciljnoj rezervi, pa ne traži ponavljanje više nego što je pokazala.</summary>
    [Fact]
    public async Task SetsHarderThanPlanned_AreReadAtTheTargetReserve()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, block =>
        {
            block.Rir = 0;
            block.Completed("Day A", Monday, (block.Bench, 80m, [10, 10, 10, 10]));
        });

        var last = (await ReadAsync(database, seed.Today)).Single(plan => plan.ExerciseId == seed.Bench).LastPerformance!;

        // 10 reps with nothing left is a set of 8 at RIR 2; one of them gets the rep.
        Assert.Equal([9, 8, 8, 8], last.TargetReps);
    }

    private static async Task<List<ExercisePlanDto>> ReadAsync(SqliteDatabase database, Guid sessionId)
    {
        await using var context = database.NewContext();
        var landmarks = new VolumeLandmarkService(context);
        var service = new SessionService(
            context,
            landmarks,
            new DeloadService(context, landmarks),
            new WeeklySetPlanner(context, landmarks, new WeeklyVolumeTargetResolver(context)),
            null!);

        return (await service.GetByIdAsync(database.UserId, sessionId, CancellationToken.None)).ExercisePlans;
    }

    private sealed class Block
    {
        public Guid Bench { get; } = Guid.NewGuid();
        public Guid Curl { get; } = Guid.NewGuid();
        public TrainingWeek Week { get; } = new() { Id = Guid.NewGuid(), WeekNumber = 1 };
        public TrainingWeek DeloadWeek { get; } = new() { Id = Guid.NewGuid(), WeekNumber = 3, IsDeload = true };
        public List<Guid> CompletedIds { get; } = [];
        public int Rir { get; set; } = 2;

        public void Completed(string day, DateTime liftedAt, params (Guid Exercise, decimal Kg, int[] Reps)[] groups) =>
            Add(Week, day, liftedAt, SessionStatus.Completed, groups);

        public void CompletedInDeload(string day, DateTime liftedAt, params (Guid Exercise, decimal Kg, int[] Reps)[] groups) =>
            Add(DeloadWeek, day, liftedAt, SessionStatus.Completed, groups);

        public void InProgress(string day, DateTime liftedAt, params (Guid Exercise, decimal Kg, int[] Reps)[] groups) =>
            Add(Week, day, liftedAt, SessionStatus.InProgress, groups);

        private void Add(TrainingWeek week, string day, DateTime liftedAt, SessionStatus status, (Guid Exercise, decimal Kg, int[] Reps)[] groups)
        {
            var session = new WorkoutSession
            {
                Id = Guid.NewGuid(),
                DayLabel = day,
                Status = status,
                CompletedAt = status == SessionStatus.Completed ? liftedAt : null,
            };
            var setNumber = 0;
            foreach (var group in groups.GroupBy(group => group.Exercise))
            {
                var plan = Plan(group.Key, session.ExercisePlans.Count + 1, 40m);
                foreach (var (_, kg, reps) in group)
                {
                    foreach (var count in reps)
                    {
                        setNumber++;
                        plan.SetLogs.Add(new SetLog
                        {
                            Id = Guid.NewGuid(),
                            SetNumber = setNumber,
                            WeightKg = kg,
                            Reps = count,
                            Rir = Rir,
                            PerformedAt = liftedAt.AddMinutes(setNumber),
                        });
                    }
                }
                session.ExercisePlans.Add(plan);
            }
            week.Sessions.Add(session);
            if (status == SessionStatus.Completed)
            {
                CompletedIds.Add(session.Id);
            }
        }
    }

    private sealed record Seeded(Guid Today, Guid Bench, Guid Curl, List<Guid> CompletedIds);

    private static async Task<Seeded> SeedAsync(
        SqliteDatabase database,
        Action<Block> history,
        Goal goal = Goal.Hypertrophy,
        bool todayIsDeload = false)
    {
        var block = new Block();
        history(block);
        var chest = Guid.NewGuid();
        var biceps = Guid.NewGuid();

        await using var db = database.NewContext();
        db.MuscleGroups.Add(new MuscleGroup { Id = chest, Name = "Chest" });
        db.MuscleGroups.Add(new MuscleGroup { Id = biceps, Name = "Biceps" });
        db.Exercises.Add(new Exercise
        {
            Id = block.Bench,
            Name = "Bench Press",
            Type = ExerciseType.Compound,
            Equipment = "Barbell",
            WeightStepKg = 2.5m,
            SuitsLowReps = true,
            Muscles = [new ExerciseMuscle { MuscleGroupId = chest, Contribution = 1.0m }]
        });
        db.Exercises.Add(new Exercise
        {
            Id = block.Curl,
            Name = "Barbell Curl",
            Type = ExerciseType.Isolation,
            Equipment = "Barbell",
            WeightStepKg = 2.5m,
            Muscles = [new ExerciseMuscle { MuscleGroupId = biceps, Contribution = 1.0m }]
        });

        var nextWeek = new TrainingWeek { Id = Guid.NewGuid(), WeekNumber = 4, IsDeload = todayIsDeload };
        var today = new WorkoutSession { Id = Guid.NewGuid(), DayLabel = "Day A", Status = SessionStatus.Planned };
        today.ExercisePlans.Add(Plan(block.Bench, 1, 80m, sets: 4));
        today.ExercisePlans.Add(Plan(block.Curl, 2, 8m));
        nextWeek.Sessions.Add(today);

        db.Mesocycles.Add(new Mesocycle
        {
            Id = Guid.NewGuid(),
            UserId = database.UserId,
            Name = "Blok",
            Goal = goal,
            ExperienceLevel = ExperienceLevel.Intermediate,
            StartDate = Monday.Date,
            IsActive = true,
            Weeks = [block.Week, block.DeloadWeek, nextWeek]
        });
        await db.SaveChangesAsync();
        return new Seeded(today.Id, block.Bench, block.Curl, block.CompletedIds);
    }

    private static ExercisePlan Plan(Guid exerciseId, int order, decimal targetKg, int sets = 3)
    {
        return new ExercisePlan
        {
            Id = Guid.NewGuid(),
            ExerciseId = exerciseId,
            Order = order,
            TargetSets = sets,
            PrescribedSets = sets,
            RepRangeMin = 8,
            RepRangeMax = 12,
            BaseRepRangeMin = 8,
            BaseRepRangeMax = 12,
            TargetRir = 2,
            TargetWeightKg = targetKg
        };
    }
}
