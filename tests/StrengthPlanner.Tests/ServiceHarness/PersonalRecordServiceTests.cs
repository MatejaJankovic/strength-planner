using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Analytics;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// What the analytics screen says about a maximum: whether it was lifted or typed, on which day, and which exercises
/// its menu starts with.
/// </summary>
public class PersonalRecordServiceTests
{
    private static readonly DateTime Start = new(2026, 11, 9, 10, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// A typed maximum above everything lifted is the best number on file, but nobody lifted it that day. The heaviest set
    /// keeps its own date: one date for both used to be the later of the two.
    /// </summary>
    [Fact]
    public async Task ATypedMaximum_IsMarked_AndTheHeaviestSetKeepsItsOwnDate()
    {
        using var database = new SqliteDatabase();
        var bench = database.AddExercise("Bench Press");
        await LogAsync(database, database.UserId, bench, Start, 100m);
        await RecordAsync(database, database.UserId, bench, 110m, OneRepMaxSource.Estimated, Start);
        await RecordAsync(database, database.UserId, bench, 120m, OneRepMaxSource.Manual, Start.AddDays(7));

        await using var db = database.NewContext();
        var record = Assert.Single(await new AnalyticsService(db).GetPersonalRecordsAsync(database.UserId));

        Assert.Equal((120m, Start.AddDays(7), true), (record.BestE1Rm, record.BestE1RmAt, record.BestE1RmIsTyped));
        Assert.Equal((100m, Start), (record.BestWeight, record.BestWeightAt));
    }

    [Theory]
    [InlineData(130, 120, false)]
    [InlineData(120, 120, false)]
    [InlineData(119, 120, true)]
    public async Task TheBestMaximum_IsTheLiftedOne_UnlessTheTypedOneIsHigher(int liftedKg, int typedKg, bool expectedTyped)
    {
        using var database = new SqliteDatabase();
        var bench = database.AddExercise("Bench Press");
        await RecordAsync(database, database.UserId, bench, liftedKg, OneRepMaxSource.Estimated, Start);
        await RecordAsync(database, database.UserId, bench, typedKg, OneRepMaxSource.Manual, Start.AddDays(7));

        await using var db = database.NewContext();
        var record = Assert.Single(await new AnalyticsService(db).GetPersonalRecordsAsync(database.UserId));

        Assert.Equal(expectedTyped, record.BestE1RmIsTyped);
        Assert.Equal(expectedTyped ? Start.AddDays(7) : Start, record.BestE1RmAt);
        Assert.Null(record.BestWeightAt);
    }

    [Fact]
    public async Task TheTrend_ShowsOneExercise_AndSaysWhichPointsWereTyped()
    {
        using var database = new SqliteDatabase();
        var bench = database.AddExercise("Bench Press");
        await RecordAsync(database, database.UserId, bench, 120m, OneRepMaxSource.Manual, Start);
        await RecordAsync(database, database.UserId, bench, 110m, OneRepMaxSource.Estimated, Start.AddDays(7));
        await RecordAsync(
            database, database.UserId, database.AddExercise("Squat"), 150m, OneRepMaxSource.Estimated, Start.AddDays(7));

        await using var db = database.NewContext();
        var points = await new AnalyticsService(db).GetE1rmTrendAsync(database.UserId, bench);

        Assert.Equal([(120m, true), (110m, false)], points.Select(point => (point.ValueKg, point.IsTyped)));
    }

    /// <summary>
    /// The estimate is stored when the workout is finished. One lifted on the ninth and finished the next morning was
    /// still lifted on the ninth, and the record and the chart say the same day as the heaviest set beside them.
    /// </summary>
    [Fact]
    public async Task AWorkoutFinishedTheNextDay_KeepsTheDayItWasLifted()
    {
        using var database = new SqliteDatabase();
        var bench = database.AddExercise("Bench Press");
        var session = await LogAsync(database, database.UserId, bench, Start, 100m);
        await RecordAsync(database, database.UserId, bench, 110m, OneRepMaxSource.Estimated, Start.AddDays(1), session);

        await using var db = database.NewContext();
        var analytics = new AnalyticsService(db);
        var record = Assert.Single(await analytics.GetPersonalRecordsAsync(database.UserId));

        Assert.Equal((Start, Start), (record.BestE1RmAt, record.BestWeightAt));
        Assert.Equal(Start, Assert.Single(await analytics.GetE1rmTrendAsync(database.UserId, bench)).RecordedAt);
    }

    /// <summary>
    /// Deleting a plan takes its sets and leaves the estimates. The estimate then says when the exercise was trained; a
    /// typed maximum says nothing about that, however recent.
    /// </summary>
    [Fact]
    public async Task WithoutSets_TheMenuFollowsTheEstimates_AndTypedMaximaComeLast()
    {
        using var database = new SqliteDatabase();
        var typed = database.AddExercise("Arnold Press");
        var bench = database.AddExercise("Bench Press");
        var squat = database.AddExercise("Squat");
        await RecordAsync(database, database.UserId, typed, 60m, OneRepMaxSource.Manual, Start.AddDays(30));
        await RecordAsync(database, database.UserId, bench, 100m, OneRepMaxSource.Estimated, Start);
        await RecordAsync(database, database.UserId, bench, 105m, OneRepMaxSource.Manual, Start.AddDays(30));
        await RecordAsync(database, database.UserId, squat, 150m, OneRepMaxSource.Estimated, Start.AddDays(2));

        await using var db = database.NewContext();
        var menu = await new AnalyticsService(db).GetE1rmExercisesAsync(database.UserId);

        Assert.Equal(["Squat", "Bench Press", "Arnold Press"], menu.Select(exercise => exercise.Exercise));
    }

    /// <summary>
    /// A deleted plan leaves an estimate newer than the sets an older plan still has. The newer of the two says when the
    /// exercise was trained last.
    /// </summary>
    [Fact]
    public async Task AnEstimateOfADeletedPlan_IsNewerThanTheSetsOfAnOlderOne()
    {
        using var database = new SqliteDatabase();
        var bench = database.AddExercise("Bench Press");
        var squat = database.AddExercise("Squat");
        await LogAsync(database, database.UserId, bench, Start, 80m);
        await LogAsync(database, database.UserId, squat, Start.AddDays(19), 100m);
        await RecordAsync(database, database.UserId, squat, 150m, OneRepMaxSource.Estimated, Start.AddDays(19));
        await RecordAsync(database, database.UserId, bench, 100m, OneRepMaxSource.Estimated, Start.AddDays(40));

        await using var db = database.NewContext();
        var menu = await new AnalyticsService(db).GetE1rmExercisesAsync(database.UserId);

        Assert.Equal(["Bench Press", "Squat"], menu.Select(exercise => exercise.Exercise));
    }

    /// <summary>
    /// The exercise trained last comes first even when its last sets gave no estimate. A maximum typed today for an
    /// exercise never trained does not jump ahead, an exercise with no maximum is not in the list, and neither is
    /// anything of another account.
    /// </summary>
    [Fact]
    public async Task TheMenu_StartsWithTheExerciseTrainedLast()
    {
        using var database = new SqliteDatabase();
        var other = database.AddUser();
        var bench = database.AddExercise("Bench Press");
        var squat = database.AddExercise("Squat");
        var curl = database.AddExercise("Curl", ExerciseType.Isolation);
        var typedOnly = database.AddExercise("Arnold Press");
        var typedToo = database.AddExercise("Zercher Squat");
        var plank = database.AddExercise("Plank", ExerciseType.Timed);
        var foreign = database.AddExercise("Row");

        await RecordAsync(database, database.UserId, bench, 100m, OneRepMaxSource.Estimated, Start.AddDays(3));
        await RecordAsync(database, database.UserId, squat, 150m, OneRepMaxSource.Estimated, Start);
        await RecordAsync(database, database.UserId, squat, 140m, OneRepMaxSource.Estimated, Start.AddDays(-7));
        await RecordAsync(database, database.UserId, typedToo, 90m, OneRepMaxSource.Manual, Start.AddDays(20));
        await RecordAsync(database, database.UserId, typedOnly, 60m, OneRepMaxSource.Manual, Start.AddDays(19));
        await RecordAsync(database, database.UserId, plank, 50m, OneRepMaxSource.Manual, Start.AddDays(19));
        await RecordAsync(database, other, foreign, 80m, OneRepMaxSource.Estimated, Start.AddDays(19));
        await LogAsync(database, database.UserId, bench, Start.AddDays(3), 80m);
        await LogAsync(database, database.UserId, squat, Start.AddDays(5), 100m);
        await LogAsync(database, database.UserId, squat, Start, 120m);
        await LogAsync(database, database.UserId, curl, Start.AddDays(9), 20m);
        await LogAsync(database, other, bench, Start.AddDays(15), 80m);

        await using var db = database.NewContext();
        var menu = await new AnalyticsService(db).GetE1rmExercisesAsync(database.UserId);

        Assert.Equal(["Squat", "Bench Press", "Arnold Press", "Zercher Squat"], menu.Select(exercise => exercise.Exercise));
        Assert.Equal(squat, menu[0].ExerciseId);
    }

    private static async Task RecordAsync(
        SqliteDatabase database, Guid userId, Guid exerciseId, decimal valueKg, OneRepMaxSource source, DateTime at, Guid? sessionId = null)
    {
        await using var db = database.NewContextFor(userId);
        db.OneRepMaxRecords.Add(new OneRepMaxRecord
        {
            Id = Guid.NewGuid(), UserId = userId, ExerciseId = exerciseId, ValueKg = valueKg, Source = source, RecordedAt = at,
            WorkoutSessionId = sessionId
        });
        await db.SaveChangesAsync();
    }

    private static async Task<Guid> LogAsync(SqliteDatabase database, Guid userId, Guid exerciseId, DateTime at, decimal weightKg)
    {
        var sessionId = Guid.NewGuid();
        await using var db = database.NewContextFor(userId);
        db.Mesocycles.Add(new Mesocycle
        {
            Id = Guid.NewGuid(), UserId = userId, Name = "Blok", DurationWeeks = 4, StartDate = Start,
            Weeks =
            [
                new TrainingWeek
                {
                    Id = Guid.NewGuid(), WeekNumber = 1,
                    Sessions =
                    [
                        new WorkoutSession
                        {
                            Id = sessionId, DayLabel = "A", Status = SessionStatus.Completed,
                            ExercisePlans =
                            [
                                new ExercisePlan
                                {
                                    Id = Guid.NewGuid(), ExerciseId = exerciseId, Order = 1, TargetSets = 3, PrescribedSets = 3,
                                    RepRangeMin = 8, RepRangeMax = 12, BaseRepRangeMin = 8, BaseRepRangeMax = 12, TargetRir = 1,
                                    SetLogs = [new SetLog { Id = Guid.NewGuid(), SetNumber = 1, WeightKg = weightKg, Reps = 8, Rir = 1, PerformedAt = at }]
                                }
                            ]
                        }
                    ]
                }
            ]
        });
        await db.SaveChangesAsync();
        return sessionId;
    }
}
