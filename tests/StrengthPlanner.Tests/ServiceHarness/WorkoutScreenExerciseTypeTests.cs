using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Analytics;
using StrengthPlanner.Infrastructure.Mesocycles;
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
    /// 10 kg korak od 2,5 kg ne staje u propis: ostaje 10, a ekran kaže da je težina preneta. Iz maksimuma bi zaokruživanjem
    /// izašlo 12,5 (pregled #200). Benč od 60 kg i dalje čita maksimum.
    /// </summary>
    [Fact]
    public async Task AfterASkippedWorkout_ALightLiftKeepsItsLoad_AndAHeavyOneReadsTheMaximum()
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
            var plans = skipped.ExercisePlans.OrderBy(plan => plan.Order).ToList();
            var loads = new[] { 60m, 10m };
            var next = new WorkoutSession { Id = nextId, DayLabel = skipped.DayLabel, Status = SessionStatus.Planned };

            for (var index = 0; index < plans.Count; index++)
            {
                plans[index].TargetWeightKg = loads[index];
                var plan = Plan(plans[index].ExerciseId, plans[index].Order);
                plan.TargetRir = 1;
                plan.TargetWeightKg = null;
                next.ExercisePlans.Add(plan);
                db.OneRepMaxRecords.Add(new OneRepMaxRecord
                {
                    Id = Guid.NewGuid(),
                    UserId = database.UserId,
                    ExerciseId = plans[index].ExerciseId,
                    // Dvanaest ponavljanja uz RIR 2 na toj težini.
                    ValueKg = Math.Round(loads[index] * 44m / 30m, 2),
                    Source = OneRepMaxSource.Estimated,
                    RecordedAt = DateTime.UtcNow
                });
            }

            db.TrainingWeeks.Add(new TrainingWeek
            {
                Id = Guid.NewGuid(),
                MesocycleId = skipped.TrainingWeek.MesocycleId,
                WeekNumber = 2,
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

        var shown = (await service.GetByIdAsync(database.UserId, nextId, CancellationToken.None)).ExercisePlans;

        Assert.Equal((67.5m, false), (shown[0].TargetWeightKg, shown[0].TargetWeightIsCarried));
        Assert.Equal((10m, true), (shown[1].TargetWeightKg, shown[1].TargetWeightIsCarried));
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
