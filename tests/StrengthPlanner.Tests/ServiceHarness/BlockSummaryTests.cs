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
    public async Task TheChange_IsBetweenComparableSetsOfTheFurthestWeeks_LargestFirst()
    {
        using var database = new SqliteDatabase();
        var seed = Seed(database);

        var summary = await ReadAsync(database, seed.Block);

        // Zgib 80 pa 85 kg sa telom je 6,3%, bench 100 pa 105 je 5%. Veslanje je rađeno samo jedne nedelje. Deload
        // nije poslednja nedelja ni za bench, iako mu je serija na istom broju ponavljanja.
        Assert.Equal(["Pull-up", "Bench Press"], summary.Exercises.Select(exercise => exercise.Exercise));
        Assert.Equal([6.3m, 5m], summary.Exercises.Select(exercise => exercise.ChangePercent));
        Assert.Equal(1, summary.NotComparable);
        var bench = summary.Exercises[1];
        Assert.Equal((1, 3), (bench.FirstWeek, bench.LastWeek));
        Assert.Equal((100m, 5, 105m, 5), (bench.First.WeightKg, bench.First.Reps, bench.Last.WeightKg, bench.Last.Reps));
        // Piše se ono što je dodato, uz telo koje je serija nosila.
        Assert.Equal((5m, 80m), (summary.Exercises[0].Last.WeightKg, summary.Exercises[0].Last.BodyweightLoadKg));
    }

    /// <summary>Serija bez snimka telesne mase (upisana ranije) i ona sa njim se ne porede: razlika bi bilo telo.</summary>
    [Fact]
    public async Task SetsWithAndWithoutTheBodyMass_AreNotCompared()
    {
        using var database = new SqliteDatabase();
        var seed = Seed(database);
        await using (var db = database.NewContext())
        {
            db.SetLogs.Single(set => set.ExercisePlan.ExerciseId == seed.PullUp && set.WeightKg == 0m).WeightKg = 40m;
            db.SetLogs.Local.Single().BodyweightLoadKg = 0m;
            await db.SaveChangesAsync();
        }

        var summary = await ReadAsync(database, seed.Block);

        Assert.Equal(["Bench Press"], summary.Exercises.Select(exercise => exercise.Exercise));
        Assert.Equal(2, summary.NotComparable);
    }

    /// <summary>
    /// Rekord obara ono što je važilo do te serije. Sopstvene procene bloka nisu „ranije“, a prva procena vežbe nije
    /// rekord.
    /// </summary>
    [Fact]
    public async Task ARecord_BeatsWhatStoodBeforeTheSet()
    {
        using var database = new SqliteDatabase();
        var seed = Seed(database);
        AddMaximum(database, seed.Bench, 118m, Start.AddDays(-30), OneRepMaxSource.Estimated);
        // Procena prve nedelje je starija od rekordne serije, ali je iz istog bloka: „do tada“ ostaje 118.
        AddMaximum(database, seed.Bench, 120m, Start.AddHours(1), OneRepMaxSource.Estimated, seed.FirstSession);
        AddMaximum(database, seed.Bench, 126m, Start.AddDays(14).AddHours(1), OneRepMaxSource.Estimated, seed.LastSession);

        var record = Assert.Single((await ReadAsync(database, seed.Block)).Records);

        Assert.Equal(("Bench Press", 126m, 118m), (record.Exercise, record.ValueKg, record.PreviousKg));
    }

    /// <summary>
    /// Maksimum upisan rukom ili iz test-serije dok je blok trajao: pre rekordne serije je ono što se obara, a posle nje
    /// ne poništava rekord (pregled #187).
    /// </summary>
    [Theory]
    [InlineData(OneRepMaxSource.Manual, 5, 122, 122.0)]
    [InlineData(OneRepMaxSource.Estimated, 5, 122, 122.0)]
    [InlineData(OneRepMaxSource.Manual, 5, 130, null)]
    [InlineData(OneRepMaxSource.Estimated, 5, 130, null)]
    [InlineData(OneRepMaxSource.Manual, 20, 130, 118.0)]
    public async Task AMaximumTypedOrTestedDuringTheBlock_CountsOnlyUpToTheSet(
        OneRepMaxSource source,
        int afterDays,
        double valueKg,
        double? expectedPreviousKg)
    {
        using var database = new SqliteDatabase();
        var seed = Seed(database);
        AddMaximum(database, seed.Bench, 118m, Start.AddDays(-30), OneRepMaxSource.Estimated);
        AddMaximum(database, seed.Bench, (decimal)valueKg, Start.AddDays(afterDays), source);

        var records = (await ReadAsync(database, seed.Block)).Records;

        Assert.Equal((decimal?)expectedPreviousKg, records.SingleOrDefault()?.PreviousKg);
    }

    /// <summary>U starijim blokovima procena treninga nema vezu sa njim, pa se ne čita kao test-serija.</summary>
    [Fact]
    public async Task InAnOlderBlock_AnEstimateWithoutALink_IsNotTakenForATestSet()
    {
        using var database = new SqliteDatabase();
        var seed = Seed(database);
        await using (var db = database.NewContext())
        {
            foreach (var session in db.WorkoutSessions)
            {
                session.CompletedAt = null;
            }

            await db.SaveChangesAsync();
        }

        AddMaximum(database, seed.Bench, 118m, Start.AddDays(-30), OneRepMaxSource.Estimated);
        AddMaximum(database, seed.Bench, 120m, Start.AddHours(1), OneRepMaxSource.Estimated);

        Assert.Equal(118m, Assert.Single((await ReadAsync(database, seed.Block)).Records).PreviousKg);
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

    private sealed record Seeded(Guid Block, Guid Bench, Guid PullUp, Guid FirstSession, Guid LastSession);

    private static async Task<BlockSummaryDto> ReadAsync(SqliteDatabase database, Guid mesocycleId)
    {
        await using var context = database.NewContext();
        return await new AnalyticsService(context).GetBlockSummaryAsync(database.UserId, mesocycleId);
    }

    private static void AddMaximum(SqliteDatabase database, Guid exerciseId, decimal valueKg, DateTime at, OneRepMaxSource source, Guid? sessionId = null)
    {
        using var db = database.NewContext();
        db.OneRepMaxRecords.Add(new OneRepMaxRecord
        {
            Id = Guid.NewGuid(), UserId = database.UserId, ExerciseId = exerciseId, ValueKg = valueKg, Source = source, RecordedAt = at,
            WorkoutSessionId = sessionId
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
        return new Seeded(block.Id, bench, pullUp, SessionOf(1), SessionOf(3));

        Guid SessionOf(int weekNumber) => block.Weeks.Single(week => week.WeekNumber == weekNumber).Sessions.Single().Id;
    }

    private static void AddWeek(
        Mesocycle block,
        int weekNumber,
        SessionStatus status,
        params (Guid ExerciseId, decimal WeightKg, int Reps, int Rir, decimal BodyKg)[] sets)
    {
        var session = new WorkoutSession { Id = Guid.NewGuid(), DayLabel = "Day A", Status = status, CompletedAt = status == SessionStatus.Completed ? Start.AddDays(7 * (weekNumber - 1)).AddHours(1) : null };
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
