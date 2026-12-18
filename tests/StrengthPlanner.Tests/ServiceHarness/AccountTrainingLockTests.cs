using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using StrengthPlanner.Application.DTOs.SetLogs;
using StrengthPlanner.Application.DTOs.Macrocycles;
using StrengthPlanner.Application.DTOs.OneRepMax;
using StrengthPlanner.Application.DTOs.Templates;
using StrengthPlanner.Application.Templates;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Analytics;
using StrengthPlanner.Infrastructure.Identity;
using StrengthPlanner.Infrastructure.Mesocycles;
using StrengthPlanner.Infrastructure.OneRepMax;
using StrengthPlanner.Infrastructure.Persistence;
using StrengthPlanner.Infrastructure.Templates;
using StrengthPlanner.Infrastructure.TrainingLogs;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// Završavanje, preskakanje i ispravka treninga, vraćanje granica volumena, izmena vežbi u bloku i
/// upis maksimuma prepisuju trening naloga na osnovu pročitanog, zato čekaju jedno na drugo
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

        AssertLockedFirst(database, commands);
    }

    [Fact]
    public async Task Starting_LocksTheAccount_BeforeAnythingElse()
    {
        using var database = new SqliteDatabase();
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);

        await Assert.ThrowsAsync<TrainingLogException>(() => SessionCompletionTests.NewService(context)
            .StartAsync(database.UserId, Guid.NewGuid(), CancellationToken.None));

        AssertLockedFirst(database, commands);
    }

    [Fact]
    public async Task Skipping_LocksTheAccount_BeforeAnythingElse()
    {
        using var database = new SqliteDatabase();
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);

        await Assert.ThrowsAsync<TrainingLogException>(() => SessionCompletionTests.NewService(context)
            .SkipAsync(database.UserId, Guid.NewGuid(), CancellationToken.None));

        AssertLockedFirst(database, commands);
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

        AssertLockedFirst(database, commands);
    }

    [Fact]
    public async Task ResettingTheVolumeLimits_LocksTheAccount_BeforeAnythingElse()
    {
        using var database = new SqliteDatabase();
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);

        await NewVolumeService(context).ResetLandmarksAsync(database.UserId, CancellationToken.None);

        AssertLockedFirst(database, commands);
    }

    /// <summary>Zaključavanje je otvorilo transakciju, pa vraćanje mora i da je potvrdi.</summary>
    [Fact]
    public async Task ResettingTheVolumeLimits_IsStillSaved()
    {
        using var database = new SqliteDatabase();
        var muscleGroupId = Guid.NewGuid();
        await using (var seed = database.NewContext())
        {
            seed.MuscleGroups.Add(new MuscleGroup { Id = muscleGroupId, Name = "Quads" });
            seed.UserVolumeLandmarks.Add(new UserVolumeLandmark
            {
                Id = Guid.NewGuid(),
                UserId = database.UserId,
                MuscleGroupId = muscleGroupId,
                Mev = 8,
                Mav = 12,
                Mrv = 20,
                UpdatedAt = DateTime.UtcNow
            });
            await seed.SaveChangesAsync();
        }

        await using (var context = database.NewContext())
        {
            await NewVolumeService(context).ResetLandmarksAsync(database.UserId, CancellationToken.None);
        }

        await using var read = database.NewContext();
        Assert.Equal(0, await read.UserVolumeLandmarks.CountAsync());
    }

    [Theory]
    [InlineData("add")]
    [InlineData("update")]
    [InlineData("delete")]
    public async Task WritingASet_LocksTheAccount_BeforeAnythingElse(string write)
    {
        using var database = new SqliteDatabase();
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);
        var sets = new SetLogService(context);

        await Assert.ThrowsAsync<TrainingLogException>(() => write switch
        {
            "add" => sets.AddSetAsync(database.UserId, Guid.NewGuid(), new AddSetLogRequest { WeightKg = 1m, Reps = 5 }),
            "update" => sets.UpdateSetAsync(database.UserId, Guid.NewGuid(), new UpdateSetLogRequest { WeightKg = 1m, Reps = 5 }),
            _ => sets.DeleteSetAsync(database.UserId, Guid.NewGuid())
        });

        AssertLockedFirst(database, commands);
    }

    [Fact]
    public async Task AddingAnExercise_LocksTheAccount_BeforeItWrites()
    {
        using var database = new SqliteDatabase();
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);

        await Assert.ThrowsAsync<TrainingLogException>(() => NewBlockEditService(context)
            .AddExerciseAsync(database.UserId, Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None));

        AssertLockedFirst(database, commands);
    }

    [Fact]
    public async Task RemovingAnExercise_LocksTheAccount_BeforeItWrites()
    {
        using var database = new SqliteDatabase();
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);

        await Assert.ThrowsAsync<TrainingLogException>(() => NewBlockEditService(context)
            .RemoveExerciseAsync(database.UserId, Guid.NewGuid(), CancellationToken.None));

        AssertLockedFirst(database, commands);
    }

    [Fact]
    public async Task SwappingAnExercise_LocksTheAccount_BeforeItReadsThePlan()
    {
        using var database = new SqliteDatabase();
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);
        var landmarks = new VolumeLandmarkService(context);
        var substitutions = new ExerciseSubstitutionService(
            context,
            new WeeklySetPlanner(context, landmarks, new WeeklyVolumeTargetResolver(context)));

        await Assert.ThrowsAsync<TrainingLogException>(() => substitutions
            .SubstituteAsync(database.UserId, Guid.NewGuid(), Guid.NewGuid(), cancellationToken: CancellationToken.None));

        AssertLockedFirst(database, commands);
        Assert.True(commands.All[0].InTransaction);
    }

    [Fact]
    public async Task RecordingAMaximum_LocksTheAccount_BeforeItWrites()
    {
        using var database = new SqliteDatabase();
        var exerciseId = database.AddExercise("Back Squat");
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);

        await new OneRepMaxService(context).AddManualAsync(
            database.UserId,
            new CreateOneRepMaxRequest { ExerciseId = exerciseId, ValueKg = 100m });

        AssertLockedFirst(database, commands);
    }

    [Fact]
    public async Task RecordingATestSet_LocksTheAccount_BeforeItWrites()
    {
        using var database = new SqliteDatabase();
        var exerciseId = database.AddExercise("Back Squat");
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);

        await new OneRepMaxService(context).AddFromSetAsync(
            database.UserId,
            new CreateOneRepMaxFromSetRequest { ExerciseId = exerciseId, WeightKg = 100m, Reps = 5, Rir = 0 });

        AssertLockedFirst(database, commands);
    }

    [Fact]
    public async Task DeletingAMaximum_LocksTheAccount_BeforeItWrites()
    {
        using var database = new SqliteDatabase();
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);

        await Assert.ThrowsAsync<TrainingLogException>(() => new OneRepMaxService(context)
            .DeleteAsync(database.UserId, Guid.NewGuid(), CancellationToken.None));

        AssertLockedFirst(database, commands);
    }

    /// <summary>
    /// Provera šablona je posle zaključavanja: brisanje ličnog šablona pita pod istim zaključavanjem da li ga
    /// neki plan čeka, pa plan ne može da izabere šablon koji se u tom trenutku briše.
    /// </summary>
    [Fact]
    public async Task CreatingAPlan_LocksTheAccount_BeforeItChecksTheTemplate()
    {
        using var database = new SqliteDatabase();
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);
        var plans = new MacrocycleService(context, generator: null!, new WorkoutTemplateResolver(context));

        await Assert.ThrowsAsync<MesocycleGenerationException>(() => plans.CreateAsync(
            database.UserId,
            new CreateMacrocycleRequest
            {
                Name = "Plan",
                StartDate = DateTime.UtcNow,
                Blocks = new List<CreateMacrocycleBlockDto> { new() { TemplateKey = CustomTemplateKey.For(Guid.NewGuid()) } }
            },
            CancellationToken.None));

        AssertLockedFirst(database, commands);
        Assert.True(commands.All[0].InTransaction, "The first command ran outside the transaction.");

        // Provera šablona je zaista stigla do baze, i to posle zaključavanja.
        Assert.Contains(commands.All.Skip(1), command => command.InTransaction
            && command.Text.Contains("UserWorkoutTemplates", StringComparison.Ordinal));
    }

    /// <summary>
    /// Čitanje aktivnog plana popravlja blok koji je ostao bez mezociklusa i pritom upisuje. Zaključavanje je prvi upis;
    /// preuzimanje bloka sledi tek posle njega.
    /// </summary>
    [Fact]
    public async Task RepairingABlockOnRead_LocksTheAccount_BeforeItClaimsTheBlock()
    {
        using var database = new SqliteDatabase();
        await using (var seed = database.NewContext())
        {
            var macrocycle = new Macrocycle
            {
                Id = Guid.NewGuid(),
                UserId = database.UserId,
                Name = "Plan",
                StartDate = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc),
                IsActive = true
            };
            macrocycle.Blocks.Add(new MacrocycleBlock
            {
                Id = Guid.NewGuid(),
                Order = 1,
                Goal = Goal.Hypertrophy,
                TemplateKey = "upper-lower",
                SetAllocation = SetAllocation.TargetVolume
            });
            seed.Macrocycles.Add(macrocycle);
            await seed.SaveChangesAsync();
        }

        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);
        var generator = new MacrocycleAllocationTests.RecordingGenerator(context);

        await new MacrocycleService(context, generator, new WorkoutTemplateResolver(context))
            .GetActiveAsync(database.UserId);

        AssertLockedFirst(database, commands);
        Assert.Single(generator.Requests);

        // Posle zaključavanja stiže preuzimanje bloka, ne pre njega.
        var claim = commands.All.FindIndex(command => command.Text.Contains("\"MacrocycleBlocks\"", StringComparison.Ordinal)
            && command.Text.TrimStart().StartsWith("UPDATE", StringComparison.Ordinal));
        var lockIndex = commands.All.FindIndex(command => command.InTransaction);
        Assert.True(claim > lockIndex, "The block was claimed before the account was locked.");
    }

    /// <summary>
    /// Čitanje je videlo aktivan plan, a dok je čekalo na zaključavanje nalog je dobio nov plan. Povučenom planu se
    /// blok ne popravlja: generator bi mu dao aktivan mezociklus i ugasio mezociklus novog plana.
    /// </summary>
    [Fact]
    public async Task RepairingABlockOnRead_LeavesAPlanThatWasRetiredWhileItWaited()
    {
        using var database = new SqliteDatabase();
        Guid macrocycleId;
        await using (var seed = database.NewContext())
        {
            var macrocycle = new Macrocycle
            {
                Id = Guid.NewGuid(),
                UserId = database.UserId,
                Name = "Plan",
                StartDate = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc),
                IsActive = true
            };
            macrocycle.Blocks.Add(new MacrocycleBlock
            {
                Id = Guid.NewGuid(),
                Order = 1,
                Goal = Goal.Hypertrophy,
                TemplateKey = "upper-lower",
                SetAllocation = SetAllocation.TargetVolume
            });
            seed.Macrocycles.Add(macrocycle);
            await seed.SaveChangesAsync();
            macrocycleId = macrocycle.Id;
        }

        await using var context = database.NewContext(new BeforeTransaction(async () =>
        {
            await using var other = database.NewContext();
            await other.Macrocycles.Where(macrocycle => macrocycle.Id == macrocycleId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(macrocycle => macrocycle.IsActive, false));
        }));
        var generator = new MacrocycleAllocationTests.RecordingGenerator(context);

        await Assert.ThrowsAsync<TrainingLogException>(() =>
            new MacrocycleService(context, generator, new WorkoutTemplateResolver(context))
                .GetActiveAsync(database.UserId));

        Assert.Empty(generator.Requests);
    }

    [Fact]
    public async Task DeletingAPlan_LocksTheAccount_BeforeItReadsThePlan()
    {
        using var database = new SqliteDatabase();
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);
        var plans = new MacrocycleService(context, generator: null!, new WorkoutTemplateResolver(context));

        await Assert.ThrowsAsync<TrainingLogException>(
            () => plans.DeleteAsync(database.UserId, Guid.NewGuid(), CancellationToken.None));

        AssertLockedFirst(database, commands);
        Assert.True(commands.All[0].InTransaction, "The first command ran outside the transaction.");
    }

    /// <summary>Granica od dvadeset šablona se proverava brojanjem: bez zaključavanja dva zahteva prođu oba.</summary>
    [Fact]
    public async Task CreatingATemplate_LocksTheAccount_BeforeItCountsTheTemplates()
    {
        using var database = new SqliteDatabase();
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);

        await Assert.ThrowsAsync<MesocycleGenerationException>(() => new CustomTemplateService(context)
            .CreateAsync(
                database.UserId,
                new SaveCustomTemplateRequest
                {
                    Name = "Nepoznata vežba",
                    Days =
                    [
                        new SaveCustomTemplateDayDto
                        {
                            Name = "Dan 1",
                            Exercises =
                            [
                                new SaveCustomTemplateExerciseDto
                                    { ExerciseId = Guid.NewGuid(), Sets = 3, RepRangeMin = 6, RepRangeMax = 8 }
                            ]
                        }
                    ]
                },
                CancellationToken.None));

        AssertLockedFirst(database, commands);
        Assert.True(commands.All[0].InTransaction, "The first command ran outside the transaction.");
    }

    [Fact]
    public async Task DeletingATemplate_LocksTheAccount_BeforeItReadsTheTemplate()
    {
        using var database = new SqliteDatabase();
        var commands = new RecordedCommands();
        await using var context = database.NewContext(commands);

        await Assert.ThrowsAsync<TrainingLogException>(() => new CustomTemplateService(context)
            .DeleteAsync(database.UserId, Guid.NewGuid(), CancellationToken.None));

        AssertLockedFirst(database, commands);
        Assert.True(commands.All[0].InTransaction, "The first command ran outside the transaction.");
    }

    /// <summary>
    /// Brisanje naloga je jedina radnja koja briše šablone a ne drži nalog: da nije prvo zaključavala nalog, ona bi
    /// držala šablone i čekala nalog, a brisanje šablona obrnuto, pa bi dva zahteva čekala jedan drugi.
    /// </summary>
    [Fact]
    public async Task ErasingAnAccount_LocksTheAccount_BeforeItDeletesAnything()
    {
        using var harness = new AccountHarness(mailEnabled: false);
        var registered = await harness.Register();
        var commands = new RecordedCommands();
        harness.Interceptors.Add(commands);

        await harness.InRequest(async services =>
        {
            var user = await services.GetRequiredService<UserManager<ApplicationUser>>()
                .FindByIdAsync(registered!.UserId.ToString());
            await services.GetRequiredService<AccountEraser>().EraseAsync(user!);
        });

        AssertLockedFirst(registered!.UserId, commands);
    }

    [Fact]
    public async Task TheLock_IsRefused_OutsideATransaction()
    {
        using var database = new SqliteDatabase();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => AccountTrainingLock.AcquireAsync(context, database.UserId, CancellationToken.None));
    }

    private static VolumeService NewVolumeService(AppDbContext context) => new(
        context,
        new VolumeLandmarkService(context),
        new WeeklyVolumeTargetResolver(context));

    private static BlockEditService NewBlockEditService(AppDbContext context)
    {
        var landmarks = new VolumeLandmarkService(context);
        return new BlockEditService(
            context,
            new WeeklySetPlanner(context, landmarks, new WeeklyVolumeTargetResolver(context)));
    }

    /// <summary>
    /// Prva naredba u transakciji zaključava red baš ovog naloga, a pre nje se ništa ne upisuje.
    /// </summary>
    private static void AssertLockedFirst(SqliteDatabase database, RecordedCommands commands) =>
        AssertLockedFirst(database.UserId, commands);

    private static void AssertLockedFirst(Guid userId, RecordedCommands commands)
    {
        var first = commands.All.FindIndex(command => command.InTransaction);
        Assert.True(first >= 0, "No command ran inside a transaction.");
        Assert.All(commands.All.Take(first), command => Assert.StartsWith("SELECT", command.Text.TrimStart()));

        var (text, _, parameters) = commands.All[first];
        Assert.StartsWith("UPDATE \"AspNetUsers\"", text.TrimStart());
        Assert.Contains("\"Id\" = @", text);
        Assert.Contains(
            parameters,
            value => string.Equals(value, userId.ToString(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Drugi zahtev koji se desi jednom, tačno pre nego što prvi otvori transakciju.</summary>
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

    private sealed class RecordedCommands : DbCommandInterceptor
    {
        public List<(string Text, bool InTransaction, string[] Parameters)> All { get; } = new();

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

        private void Record(DbCommand command) => All.Add((
            command.CommandText,
            command.Transaction is not null,
            command.Parameters.Cast<DbParameter>().Select(parameter => $"{parameter.Value}").ToArray()));
    }
}
