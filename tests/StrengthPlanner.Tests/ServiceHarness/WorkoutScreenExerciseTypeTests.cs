using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Analytics;
using StrengthPlanner.Infrastructure.Mesocycles;
using StrengthPlanner.Infrastructure.Persistence;
using StrengthPlanner.Infrastructure.TrainingLogs;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// Ekran treninga predlaže zagrevanje i ploče samo uz složenu vežbu sa šipkom, pa mora da zna
/// tip vežbe. Oprema je ista za čučanj i za pregib (oba "Barbell"), a šipka od 20 kg važi samo
/// za prvi: bez tipa bi ekran pregibu od 25 kg predlagao ploče koje na EZ šipci ne postoje.
/// </summary>
public class WorkoutScreenExerciseTypeTests
{
    [Fact]
    public async Task TheWorkoutScreen_ReceivesTheExerciseType_OfEveryPlan()
    {
        using var database = new SqliteDatabase();
        var sessionId = await SeedAsync(database);

        await using var context = database.NewContext();
        var landmarks = new VolumeLandmarkService(context);
        var service = new SessionService(
            context,
            landmarks,
            new DeloadService(context, landmarks),
            new WeeklySetPlanner(context, landmarks, new WeeklyVolumeTargetResolver(context)),
            null!);

        var session = await service.GetByIdAsync(database.UserId, sessionId, CancellationToken.None);

        // Isti "Barbell" za oba, a tip ih razlikuje.
        Assert.Equal(["Barbell", "Barbell"], session.ExercisePlans.Select(plan => plan.Equipment));
        Assert.Equal(["Compound", "Isolation"], session.ExercisePlans.Select(plan => plan.ExerciseType));
    }

    /// <summary>
    /// Prethodni trening istog dana je preskočen, pa treća nedelja nema upisanu težinu i računa se pri otvaranju. Pregibu od
    /// 10 kg maksimum daje 11,3 za novi propis: ostaje 10, jer se zaokružuje naniže. Na najbliži korak bi izašlo 12,5, što
    /// vežbač nije zaradio (pregled #200). Benč od 60 kg dobija svojih 67,5.
    /// </summary>
    [Fact]
    public async Task AfterASkippedWorkout_TheLoadComesFromTheMaximum_RoundedDown()
    {
        var shown = await OpenAfterASkippedWorkoutAsync((60m, 10m), (8, 12, 2), (8, 12, 1));

        Assert.Equal([(67.5m, false), (10m, false)], shown);
    }

    /// <summary>
    /// Deload je 90% pune težine i kad je nedelja pre njega preskočena. U bloku održavanja se RIR menja samo sa 3 na 4, pa bi
    /// iz maksimuma ostala puna težina.
    /// </summary>
    [Fact]
    public async Task ADeloadAfterASkippedWorkout_IsNinetyPercentOfTheLoad()
    {
        var shown = await OpenAfterASkippedWorkoutAsync((60m, 40m), (8, 12, 3), (8, 12, 4), deload: true);

        Assert.Equal([(55m, true), (35m, true)], shown);
    }

    /// <summary>Opseg preko Epley granice: maksimum potiče iz stare, lakše serije, pa govori ranija težina.</summary>
    [Fact]
    public async Task ALongRangeAfterASkippedWorkout_ReadsTheEarlierLoad()
    {
        var shown = await OpenAfterASkippedWorkoutAsync((60m, 40m), (10, 20, 2), (10, 20, 1));

        Assert.Equal([(62.5m, true), (40m, true)], shown);
    }

    /// <summary>
    /// Isti propis: progresija je za preskočen trening upisala 16 kg, a maksimum od 14 kg x 12 uz RIR 2 daje 15,8, dakle 14
    /// naniže. Zarađen korak čeka, i kad je trening preskočen i kad je vežba tada zamenjena samo za taj trening.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnEarnedStep_WaitsForTheNextWorkoutOfTheSamePrescription(bool swappedForThatWorkout)
    {
        var shown = await OpenAfterASkippedWorkoutAsync(
            (60m, 16m), (8, 12, 1), (8, 12, 1), swapped: swappedForThatWorkout, curlMaximumKg: 20.53m);

        Assert.Equal((16m, true), shown[1]);
    }

    private static async Task<List<(decimal? Kg, bool IsCarried)>> OpenAfterASkippedWorkoutAsync(
        (decimal Bench, decimal Curl) loads,
        (int Min, int Max, int Rir) skippedWeek,
        (int Min, int Max, int Rir) openedWeek,
        bool deload = false,
        bool swapped = false,
        decimal? curlMaximumKg = null)
    {
        using var database = new SqliteDatabase();
        var skippedId = await SeedAsync(database);
        var nextId = Guid.NewGuid();

        await using (var db = database.NewContext())
        {
            var skipped = await db.WorkoutSessions
                .Include(session => session.TrainingWeek)
                .Include(session => session.ExercisePlans)
                .SingleAsync(session => session.Id == skippedId);
            skipped.Status = SessionStatus.Skipped;
            var next = new WorkoutSession { Id = nextId, DayLabel = skipped.DayLabel, Status = SessionStatus.Planned };

            foreach (var plan in skipped.ExercisePlans)
            {
                var loadKg = plan.Order == 1 ? loads.Bench : loads.Curl;
                (plan.RepRangeMin, plan.RepRangeMax, plan.TargetRir) = skippedWeek;
                plan.TargetWeightKg = loadKg;

                var opened = Plan(plan.ExerciseId, plan.Order);
                (opened.RepRangeMin, opened.RepRangeMax, opened.TargetRir) = openedWeek;
                opened.TargetWeightKg = null;
                next.ExercisePlans.Add(opened);
                db.OneRepMaxRecords.Add(new OneRepMaxRecord
                {
                    Id = Guid.NewGuid(),
                    UserId = database.UserId,
                    ExerciseId = plan.ExerciseId,
                    // Dvanaest ponavljanja uz RIR 2 na toj težini.
                    ValueKg = plan.Order == 2 && curlMaximumKg is not null
                        ? curlMaximumKg.Value
                        : Math.Round(loadKg * 44m / 30m, 2),
                    Source = OneRepMaxSource.Estimated,
                    RecordedAt = DateTime.UtcNow
                });

                if (swapped && plan.Order == 2)
                {
                    (plan.ReplacedExerciseId, plan.ReplacedTargetWeightKg) = (plan.ExerciseId, plan.TargetWeightKg);
                    (plan.ExerciseId, plan.TargetWeightKg) = (await AddCableCurlAsync(db), null);
                }
            }

            db.TrainingWeeks.Add(new TrainingWeek
            {
                Id = Guid.NewGuid(),
                MesocycleId = skipped.TrainingWeek.MesocycleId,
                WeekNumber = 2,
                IsDeload = deload,
                Sessions = [next]
            });
            await db.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        var landmarks = new VolumeLandmarkService(context);
        var service = new SessionService(
            context,
            landmarks,
            new DeloadService(context, landmarks),
            new WeeklySetPlanner(context, landmarks, new WeeklyVolumeTargetResolver(context)),
            null!);

        return (await service.GetByIdAsync(database.UserId, nextId, CancellationToken.None)).ExercisePlans
            .Select(plan => (plan.TargetWeightKg, plan.TargetWeightIsCarried))
            .ToList();
    }

    private static async Task<Guid> AddCableCurlAsync(AppDbContext db)
    {
        var id = Guid.NewGuid();
        db.Exercises.Add(new Exercise
        {
            Id = id,
            Name = "Cable Curl",
            Type = ExerciseType.Isolation,
            Equipment = "Cable",
            WeightStepKg = 2.5m,
            Muscles = [new ExerciseMuscle { MuscleGroupId = (await db.MuscleGroups.SingleAsync(group => group.Name == "Biceps")).Id, Contribution = 1.0m }]
        });
        return id;
    }

    private static async Task<Guid> SeedAsync(SqliteDatabase database)
    {
        var chest = Guid.NewGuid();
        var biceps = Guid.NewGuid();
        var bench = Guid.NewGuid();
        var curl = Guid.NewGuid();
        var sessionId = Guid.NewGuid();

        await using var db = database.NewContext();
        db.MuscleGroups.Add(new MuscleGroup { Id = chest, Name = "Chest" });
        db.MuscleGroups.Add(new MuscleGroup { Id = biceps, Name = "Biceps" });
        db.Exercises.Add(new Exercise
        {
            Id = bench,
            Name = "Bench Press",
            Type = ExerciseType.Compound,
            Equipment = "Barbell",
            WeightStepKg = 2.5m,
            SuitsLowReps = true,
            Muscles = [new ExerciseMuscle { MuscleGroupId = chest, Contribution = 1.0m }]
        });
        db.Exercises.Add(new Exercise
        {
            Id = curl,
            Name = "Barbell Curl",
            Type = ExerciseType.Isolation,
            Equipment = "Barbell",
            WeightStepKg = 2.5m,
            Muscles = [new ExerciseMuscle { MuscleGroupId = biceps, Contribution = 1.0m }]
        });

        var week = new TrainingWeek { Id = Guid.NewGuid(), WeekNumber = 1 };
        var session = new WorkoutSession { Id = sessionId, DayLabel = "Day A", Status = SessionStatus.Planned };
        session.ExercisePlans.Add(Plan(bench, order: 1));
        session.ExercisePlans.Add(Plan(curl, order: 2));
        week.Sessions.Add(session);

        db.Mesocycles.Add(new Mesocycle
        {
            Id = Guid.NewGuid(),
            UserId = database.UserId,
            Name = "Blok",
            Goal = Goal.Hypertrophy,
            ExperienceLevel = ExperienceLevel.Intermediate,
            StartDate = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc),
            IsActive = true,
            Weeks = [week]
        });
        await db.SaveChangesAsync();
        return sessionId;
    }

    private static ExercisePlan Plan(Guid exerciseId, int order)
    {
        return new ExercisePlan
        {
            Id = Guid.NewGuid(),
            ExerciseId = exerciseId,
            Order = order,
            TargetSets = 3,
            PrescribedSets = 3,
            RepRangeMin = 8,
            RepRangeMax = 12,
            BaseRepRangeMin = 8,
            BaseRepRangeMax = 12,
            TargetRir = 2,
            TargetWeightKg = 40m
        };
    }
}
