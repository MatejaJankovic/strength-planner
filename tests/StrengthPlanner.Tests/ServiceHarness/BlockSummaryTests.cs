using StrengthPlanner.Application.DTOs.Analytics;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Analytics;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// Rezime bloka (izveštaj o testiranju: posle 16/16 treninga ostaje samo spisak završenih nedelja). Blok ima tri
/// trenažne nedelje i deload, jedan trening nedeljno, i drugi je preskočen.
/// </summary>
public class BlockSummaryTests
{
    private static readonly DateTime Start = new(2026, 11, 2, 17, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task AFinishedBlock_CountsWorkoutsAndTonnage_WithTheDeloadAndTheBodyMass()
    {
        using var database = new SqliteDatabase();
        var seed = Seed(database);

        var summary = await ReadAsync(database, seed.Block);

        Assert.True(summary.IsFinished);
        Assert.Equal((3, 1, 4), (summary.CompletedSessions, summary.SkippedSessions, summary.TotalSessions));
        Assert.Equal(6, summary.SetCount);
        // Bench 100x5, 105x5, 90x5 (deload); zgib sa 80 kg tela: 80x8, 85x8; veslanje 60x10.
        Assert.Equal(500m + 525m + 450m + 640m + 680m + 600m, summary.TonnageKg);
    }

    [Fact]
    public async Task TheChange_IsFromTheFirstToTheLastTrainingWeek_LargestFirst()
    {
        using var database = new SqliteDatabase();
        var seed = Seed(database);

        var summary = await ReadAsync(database, seed.Block);

        // Veslanje je rađeno samo jedne nedelje, pa promene nema. Deload nije poslednja nedelja ni za bench.
        Assert.Equal(["Pull-up", "Bench Press"], summary.Exercises.Select(exercise => exercise.Exercise));
        var bench = summary.Exercises[1];
        Assert.Equal((1, 3), (bench.FirstWeek, bench.LastWeek));
        Assert.Equal((120m, 126m), (bench.FirstKg, bench.LastKg));
        Assert.Equal(5m, bench.ChangePercent);
        Assert.False(bench.IsBodyweight);
        Assert.True(summary.Exercises[0].IsBodyweight);
    }

    /// <summary>
    /// Rekord obara ono što je važilo pre bloka. Prva procena vežbe nije rekord, kao ni u rezimeu treninga, a ni
    /// procena ispod maksimuma koji je vežbač sam upisao dok je blok trajao. Procene iz bloka nisu „ranije“.
    /// </summary>
    [Fact]
    public async Task ARecord_BeatsWhatStoodBeforeTheBlock()
    {
        using var database = new SqliteDatabase();
        var seed = Seed(database);
        AddMaximum(database, seed.Bench, 118m, Start.AddDays(-30), OneRepMaxSource.Estimated);
        AddMaximum(database, seed.Bench, 126m, Start.AddDays(14), OneRepMaxSource.Estimated);
        AddMaximum(database, seed.PullUp, 100m, Start.AddDays(-30), OneRepMaxSource.Manual);
        AddMaximum(database, seed.PullUp, 150m, Start.AddDays(5), OneRepMaxSource.Manual);

        var record = Assert.Single((await ReadAsync(database, seed.Block)).Records);

        Assert.Equal(("Bench Press", 126m, 118m), (record.Exercise, record.ValueKg, record.PreviousKg));
    }

    [Fact]
    public async Task ABlockWithAWorkoutLeft_IsNotFinished_AndASetOfAnOpenWorkoutIsNotCounted()
    {
        using var database = new SqliteDatabase();
        var seed = Seed(database);
        await using (var db = database.NewContext())
        {
            db.WorkoutSessions.Single(session => session.TrainingWeek.WeekNumber == 4).Status = SessionStatus.InProgress;
            await db.SaveChangesAsync();
        }

        var summary = await ReadAsync(database, seed.Block);

        Assert.False(summary.IsFinished);
        Assert.Equal(5, summary.SetCount);
    }

    [Fact]
    public async Task TheSummary_KnowsWhetherThePlanGoesOn()
    {
        using var database = new SqliteDatabase();
        var seed = Seed(database);
        var plan = new Macrocycle { Id = Guid.NewGuid(), UserId = database.UserId, Name = "Plan", StartDate = Start, IsActive = true };
        plan.Blocks.Add(new MacrocycleBlock { Id = Guid.NewGuid(), Order = 1, Goal = Goal.Strength, TemplateKey = "x", MesocycleId = seed.Block });
        await using (var db = database.NewContext())
        {
            db.Macrocycles.Add(plan);
            await db.SaveChangesAsync();
        }

        Assert.False((await ReadAsync(database, seed.Block)).HasNextBlock);

        await using (var db = database.NewContext())
        {
            db.MacrocycleBlocks.Add(new MacrocycleBlock
            {
                Id = Guid.NewGuid(), MacrocycleId = plan.Id, Order = 2, Goal = Goal.Hypertrophy, TemplateKey = "x"
            });
            await db.SaveChangesAsync();
        }

        Assert.True((await ReadAsync(database, seed.Block)).HasNextBlock);
    }

    [Fact]
    public async Task AnotherUsersBlock_IsNotFound()
    {
        using var database = new SqliteDatabase();
        var seed = Seed(database);
        await using var context = database.NewContext();

        var error = await Assert.ThrowsAsync<TrainingLogException>(() =>
            new AnalyticsService(context).GetBlockSummaryAsync(Guid.NewGuid(), seed.Block));

        Assert.Equal(TrainingLogErrorType.NotFound, error.ErrorType);
    }

    private sealed record Seeded(Guid Block, Guid Bench, Guid PullUp);

    private static async Task<BlockSummaryDto> ReadAsync(SqliteDatabase database, Guid mesocycleId)
    {
        await using var context = database.NewContext();
        return await new AnalyticsService(context).GetBlockSummaryAsync(database.UserId, mesocycleId);
    }

    private static void AddMaximum(SqliteDatabase database, Guid exerciseId, decimal valueKg, DateTime at, OneRepMaxSource source)
    {
        using var db = database.NewContext();
        db.OneRepMaxRecords.Add(new OneRepMaxRecord
        {
            Id = Guid.NewGuid(), UserId = database.UserId, ExerciseId = exerciseId, ValueKg = valueKg, Source = source, RecordedAt = at
        });
        db.SaveChanges();
    }

    private static Seeded Seed(SqliteDatabase database)
    {
        var bench = database.AddExercise("Bench Press");
        var pullUp = database.AddExercise("Pull-up", equipment: "Bodyweight");
        var row = database.AddExercise("Row");
        using var db = database.NewContext();
        var block = new Mesocycle
        {
            Id = Guid.NewGuid(),
            UserId = database.UserId,
            Name = "Blok",
            Goal = Goal.Strength,
            ExperienceLevel = ExperienceLevel.Intermediate,
            StartDate = Start,
            IsActive = true
        };
        AddWeek(block, 1, SessionStatus.Completed, (bench, 100m, 5, 1, 0m), (pullUp, 0m, 8, 1, 80m), (row, 60m, 10, 1, 0m));
        AddWeek(block, 2, SessionStatus.Skipped);
        AddWeek(block, 3, SessionStatus.Completed, (bench, 105m, 5, 1, 0m), (pullUp, 5m, 8, 1, 80m));
        AddWeek(block, 4, SessionStatus.Completed, (bench, 90m, 5, 1, 0m));
        block.Weeks.Single(week => week.WeekNumber == 4).IsDeload = true;
        db.Mesocycles.Add(block);
        db.SaveChanges();
        return new Seeded(block.Id, bench, pullUp);
    }

    private static void AddWeek(
        Mesocycle block,
        int weekNumber,
        SessionStatus status,
        params (Guid ExerciseId, decimal WeightKg, int Reps, int Rir, decimal BodyKg)[] sets)
    {
        var session = new WorkoutSession { Id = Guid.NewGuid(), DayLabel = "Day A", Status = status };
        foreach (var set in sets)
        {
            session.ExercisePlans.Add(new ExercisePlan
            {
                Id = Guid.NewGuid(),
                ExerciseId = set.ExerciseId,
                Order = session.ExercisePlans.Count + 1,
                TargetSets = 1,
                PrescribedSets = 1,
                RepRangeMin = 5,
                RepRangeMax = 8,
                BaseRepRangeMin = 5,
                BaseRepRangeMax = 8,
                TargetRir = 1,
                SetLogs =
                [
                    new SetLog
                    {
                        Id = Guid.NewGuid(),
                        SetNumber = 1,
                        WeightKg = set.WeightKg,
                        Reps = set.Reps,
                        Rir = set.Rir,
                        BodyweightLoadKg = set.BodyKg,
                        PerformedAt = Start.AddDays(7 * (weekNumber - 1))
                    }
                ]
            });
        }

        block.Weeks.Add(new TrainingWeek { Id = Guid.NewGuid(), WeekNumber = weekNumber, Sessions = [session] });
    }
}
