using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Infrastructure.Analytics;
using StrengthPlanner.Infrastructure.Mesocycles;
using StrengthPlanner.Infrastructure.Persistence;
using StrengthPlanner.Infrastructure.TrainingLogs;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// Završavanje, preskakanje i ispravka treninga i vraćanje granica volumena čitaju nedelje i granice
/// naloga pa ih upisuju na osnovu pročitanog, zato čekaju jedno na drugo
/// (<see cref="AccountTrainingLock"/>). Samo čekanje SQLite u memoriji ne može da pokaže - provereno je
/// na PostgreSQL-u - ali može ono od čega zavisi: da je zaključavanje prva naredba transakcije. Kasnije
/// uzeto, ne bi štitilo ono što je pre njega pročitano, a dva zahteva bi mogla da čekaju jedan drugog.
/// </summary>
public class AccountTrainingLockTests
{
    [Fact]
    public async Task Completing_LocksTheAccount_BeforeAnythingElse()
    {
        using var database = new SqliteDatabase();
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);

        await Assert.ThrowsAsync<TrainingLogException>(() => SessionCompletionTests.NewService(context)
            .CompleteAsync(database.UserId, Guid.NewGuid(), null, CancellationToken.None));

        AssertLockedFirst(commands);
    }

    [Fact]
    public async Task Skipping_LocksTheAccount_BeforeAnythingElse()
    {
        using var database = new SqliteDatabase();
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);

        await Assert.ThrowsAsync<TrainingLogException>(() => SessionCompletionTests.NewService(context)
            .SkipAsync(database.UserId, Guid.NewGuid(), CancellationToken.None));

        AssertLockedFirst(commands);
    }

    [Fact]
    public async Task Correcting_LocksTheAccount_BeforeAnythingElse()
    {
        using var database = new SqliteDatabase();
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);
        var landmarks = new VolumeLandmarkService(context);
        var revisions = new SessionRevisionService(
            context,
            landmarks,
            new DeloadService(context, landmarks),
            new WeeklySetPlanner(context, landmarks, new WeeklyVolumeTargetResolver(context)));

        await Assert.ThrowsAsync<TrainingLogException>(
            () => revisions.ReviseAsync(database.UserId, Guid.NewGuid(), CancellationToken.None));

        AssertLockedFirst(commands);
    }

    [Fact]
    public async Task ResettingTheVolumeLimits_LocksTheAccount_BeforeAnythingElse()
    {
        using var database = new SqliteDatabase();
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);
        var volume = new VolumeService(
            context,
            new VolumeLandmarkService(context),
            new WeeklyVolumeTargetResolver(context));

        await volume.ResetLandmarksAsync(database.UserId, CancellationToken.None);

        AssertLockedFirst(commands);
    }

    [Fact]
    public async Task TheLock_IsRefused_OutsideATransaction()
    {
        using var database = new SqliteDatabase();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => AccountTrainingLock.AcquireAsync(context, database.UserId, CancellationToken.None));
    }

    private static void AssertLockedFirst(RecordedCommands commands)
    {
        var (text, inTransaction) = commands.All[0];
        Assert.StartsWith("UPDATE \"AspNetUsers\"", text.TrimStart());
        Assert.True(inTransaction);
    }

    private sealed class RecordedCommands : DbCommandInterceptor
    {
        public List<(string Text, bool InTransaction)> All { get; } = new();

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Record(command);
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Record(command);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        private void Record(DbCommand command) => All.Add((command.CommandText, command.Transaction is not null));
    }
}
