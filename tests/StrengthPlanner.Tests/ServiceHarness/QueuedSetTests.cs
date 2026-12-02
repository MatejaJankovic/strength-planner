using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StrengthPlanner.Application.DTOs.SetLogs;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.TrainingLogs;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// A set can wait on the phone while there is no connection, and be sent more than once when the answer to a send
/// is lost. The phone chooses the id, so a repeated send finds the set instead of making a second one; it says
/// which exercise it was done on, and how long ago.
/// </summary>
public class QueuedSetTests
{
    [Fact]
    public async Task ARequestWithoutTheNewFields_WorksAsBefore()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database);
        var before = DateTime.UtcNow;

        var set = await AddAsync(database, seed.Plan, Request());

        Assert.NotEqual(Guid.Empty, set.Id);
        Assert.Equal(1, set.SetNumber);
        Assert.InRange(set.PerformedAt, before.AddSeconds(-1), DateTime.UtcNow.AddSeconds(1));
    }

    [Fact]
    public async Task ARepeatedRequest_ReturnsTheStoredSet_AndAddsNothing()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database);
        var id = Guid.NewGuid();

        var first = await AddAsync(database, seed.Plan, Request(id));
        // The repeat carries other numbers: it is answered with what is stored, not written over it.
        var repeated = Request(id);
        repeated.Reps = 5;
        var second = await AddAsync(database, seed.Plan, repeated);

        Assert.Equal(id, first.Id);
        Assert.Equal(id, second.Id);
        Assert.Equal(first.SetNumber, second.SetNumber);
        Assert.Equal(10, second.Reps);
        Assert.Equal(1, await CountAsync(database, seed.Plan));
    }

    /// <summary>
    /// The set is stored. Saying "the workout is over" to the repeat would tell the phone it never was, and the
    /// lifter would enter it again or throw it away.
    /// </summary>
    [Fact]
    public async Task ARepeatedRequest_IsAnswered_EvenAfterTheWorkoutCanNoLongerBeChanged()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database);
        var id = Guid.NewGuid();
        await AddAsync(database, seed.Plan, Request(id));
        await CloseAsync(database, seed);

        var repeated = await AddAsync(database, seed.Plan, Request(id));

        Assert.Equal(id, repeated.Id);
        var refused = await Assert.ThrowsAsync<TrainingLogException>(() => AddAsync(database, seed.Plan, Request(Guid.NewGuid())));
        Assert.Equal(TrainingLogErrorType.Conflict, refused.ErrorType);
    }

    [Fact]
    public async Task ARepeatedRequest_IsAnswered_EvenAfterTheSlotGotAnotherExercise()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database);
        var id = Guid.NewGuid();
        await AddAsync(database, seed.Plan, Request(id, seed.Squat));
        await GiveTheSlotAsync(database, seed.Plan, seed.Curl);

        var repeated = await AddAsync(database, seed.Plan, Request(id, seed.Squat));

        Assert.Equal(id, repeated.Id);
    }

    [Fact]
    public async Task ASetDoneOnAnExerciseTheSlotNoLongerHolds_IsRefused()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database);
        await GiveTheSlotAsync(database, seed.Plan, seed.Curl);

        var refused = await Assert.ThrowsAsync<TrainingLogException>(
            () => AddAsync(database, seed.Plan, Request(Guid.NewGuid(), seed.Squat)));

        Assert.Equal(TrainingLogErrorType.Conflict, refused.ErrorType);
        Assert.Equal(0, await CountAsync(database, seed.Plan));
        await AddAsync(database, seed.Plan, Request(Guid.NewGuid(), seed.Curl));
        Assert.Equal(1, await CountAsync(database, seed.Plan));
    }

    [Fact]
    public async Task AnIdUsedByAnotherPlan_IsAConflict_AndNotAnError()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database);
        var id = Guid.NewGuid();
        await AddAsync(database, seed.Plan, Request(id));

        var refused = await Assert.ThrowsAsync<TrainingLogException>(() => AddAsync(database, seed.OtherPlan, Request(id)));

        Assert.Equal(TrainingLogErrorType.Conflict, refused.ErrorType);
        Assert.Equal(0, await CountAsync(database, seed.OtherPlan));
    }

    [Fact]
    public async Task AnotherAccount_CannotReachThePlan_AndLearnsNothingFromAKnownSetId()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database);
        var id = Guid.NewGuid();
        await AddAsync(database, seed.Plan, Request(id));
        var stranger = database.AddUser();

        await using var context = database.NewContextFor(stranger);
        var refused = await Assert.ThrowsAsync<TrainingLogException>(
            () => new SetLogService(context).AddSetAsync(stranger, seed.Plan, Request(id)));

        // The plan is looked up first, so the answer is the same whether the id exists or not.
        Assert.Equal(TrainingLogErrorType.NotFound, refused.ErrorType);
    }

    [Fact]
    public async Task AnEmptyId_IsRefused()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database);

        var refused = await Assert.ThrowsAsync<TrainingLogException>(() => AddAsync(database, seed.Plan, Request(Guid.Empty)));

        Assert.Equal(TrainingLogErrorType.Validation, refused.ErrorType);
    }

    [Fact]
    public async Task ASetThatWaited_IsStampedWithWhenItWasDone()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database);
        var request = Request(Guid.NewGuid());
        request.AgeSeconds = 7200;
        var before = DateTime.UtcNow;

        var set = await AddAsync(database, seed.Plan, request);

        Assert.InRange(set.PerformedAt, before.AddHours(-2).AddSeconds(-1), DateTime.UtcNow.AddHours(-2).AddSeconds(1));
    }

    /// <summary>
    /// A correction keeps its own rule: the set belongs to the finished workout, however long the phone waited.
    /// </summary>
    [Fact]
    public async Task ASetAddedToAFinishedWorkout_TakesTheWorkoutsTime_NotItsAge()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database);
        var first = await AddAsync(database, seed.Plan, Request(Guid.NewGuid()));
        await using (var db = database.NewContext())
        {
            await db.WorkoutSessions
                .Where(session => session.Id == seed.Session)
                .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.Status, SessionStatus.Completed));
        }

        var request = Request(Guid.NewGuid());
        request.AgeSeconds = 7200;
        var added = await AddAsync(database, seed.Plan, request);

        Assert.Equal(first.PerformedAt, added.PerformedAt);
    }

    /// <summary>
    /// The workout is read after the lock is held. A completion that lands just before it is therefore seen, and
    /// the set is refused instead of being stored in a workout whose sets have already been counted.
    /// </summary>
    [Fact]
    public async Task ASetArrivingAsTheWorkoutIsClosed_IsRefused()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database);
        await using var context = database.NewContext(new BeforeTransaction(() => CloseAsync(database, seed)));

        var refused = await Assert.ThrowsAsync<TrainingLogException>(
            () => new SetLogService(context).AddSetAsync(database.UserId, seed.Plan, Request(Guid.NewGuid())));

        Assert.Equal(TrainingLogErrorType.Conflict, refused.ErrorType);
        Assert.Equal(0, await CountAsync(database, seed.Plan));
    }

    private static AddSetLogRequest Request(Guid? id = null, Guid? exerciseId = null) =>
        new() { Id = id, ExerciseId = exerciseId, WeightKg = 100m, Reps = 10, Rir = 1 };

    private static async Task<SetLogDto> AddAsync(SqliteDatabase database, Guid planId, AddSetLogRequest request)
    {
        await using var context = database.NewContext();
        return await new SetLogService(context).AddSetAsync(database.UserId, planId, request);
    }

    private static async Task<int> CountAsync(SqliteDatabase database, Guid planId)
    {
        await using var db = database.NewContext();
        return await db.SetLogs.CountAsync(set => set.ExercisePlanId == planId);
    }

    /// <summary>Finishes the workout and starts the same day of the next week, which ends the correction window.</summary>
    private static async Task CloseAsync(SqliteDatabase database, Seed seed)
    {
        await using var db = database.NewContext();
        await db.WorkoutSessions
            .Where(session => session.Id == seed.Session)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.Status, SessionStatus.Completed));
        await db.WorkoutSessions
            .Where(session => session.Id == seed.NextSession)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.Status, SessionStatus.InProgress));
    }

    private static async Task GiveTheSlotAsync(SqliteDatabase database, Guid planId, Guid exerciseId)
    {
        await using var db = database.NewContext();
        await db.ExercisePlans
            .Where(plan => plan.Id == planId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(plan => plan.ExerciseId, exerciseId));
    }

    /// <summary>
    /// A block with one day a week for two weeks. The first workout is under way and has two slots (a squat and a
    /// curl); the second is planned.
    /// </summary>
    private static async Task<Seed> SeedAsync(SqliteDatabase database)
    {
        var squat = new Exercise { Id = Guid.NewGuid(), Name = "Back Squat", Type = ExerciseType.Compound, Equipment = "Barbell", WeightStepKg = 2.5m };
        var curl = new Exercise { Id = Guid.NewGuid(), Name = "Barbell Curl", Type = ExerciseType.Isolation, Equipment = "Barbell", WeightStepKg = 2.5m };

        var mesocycle = new Mesocycle
        {
            Id = Guid.NewGuid(),
            UserId = database.UserId,
            Name = "Blok",
            Goal = Goal.Hypertrophy,
            ExperienceLevel = ExperienceLevel.Intermediate,
            StartDate = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc),
            IsActive = true
        };

        ExercisePlan Slot(Exercise exercise, int order) => new()
        {
            Id = Guid.NewGuid(),
            ExerciseId = exercise.Id,
            Order = order,
            TargetSets = 3,
            PrescribedSets = 3,
            RepRangeMin = 8,
            RepRangeMax = 12,
            TargetRir = 1
        };

        WorkoutSession Day(int weekNumber, SessionStatus status, params ExercisePlan[] plans)
        {
            var week = new TrainingWeek { Id = Guid.NewGuid(), WeekNumber = weekNumber };
            var session = new WorkoutSession { Id = Guid.NewGuid(), DayLabel = "Day A", Status = status };
            foreach (var plan in plans)
            {
                session.ExercisePlans.Add(plan);
            }

            week.Sessions.Add(session);
            mesocycle.Weeks.Add(week);
            return session;
        }

        var planOne = Slot(squat, 1);
        var planTwo = Slot(curl, 2);
        var first = Day(1, SessionStatus.InProgress, planOne, planTwo);
        var next = Day(2, SessionStatus.Planned, Slot(squat, 1));

        await using var db = database.NewContext();
        db.Exercises.AddRange(squat, curl);
        db.Mesocycles.Add(mesocycle);
        await db.SaveChangesAsync();
        return new Seed(first.Id, next.Id, planOne.Id, planTwo.Id, squat.Id, curl.Id);
    }

    private sealed record Seed(Guid Session, Guid NextSession, Guid Plan, Guid OtherPlan, Guid Squat, Guid Curl);

    /// <summary>Another request that happens once, right before the first one opens its transaction.</summary>
    private sealed class BeforeTransaction(Func<Task> otherRequest) : DbTransactionInterceptor
    {
        private bool _done;

        public override async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection,
            TransactionStartingEventData eventData,
            InterceptionResult<DbTransaction> result,
            CancellationToken cancellationToken = default)
        {
            if (!_done)
            {
                _done = true;
                await otherRequest();
            }

            return result;
        }
    }
}
