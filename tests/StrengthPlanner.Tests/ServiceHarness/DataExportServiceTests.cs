using System.Reflection;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using StrengthPlanner.API.Controllers;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Identity;
using StrengthPlanner.Infrastructure.Persistence;
using StrengthPlanner.Infrastructure.Privacy;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// The copy of their data holds a row of every table that carries a lifter's data, and nobody else's.
/// Two accounts get the same set of rows, each marked with its owner's word.
/// </summary>
public class DataExportServiceTests : IDisposable
{
    private readonly SqliteDatabase _database = new();

    public void Dispose() => _database.Dispose();

    /// <summary>
    /// One row in every owned table. Returns, by table name, the value that identifies the row: its id, or
    /// for the two tables without one (see <see cref="IdColumn"/>) the column that stands for it.
    /// </summary>
    private Dictionary<string, Guid> Seed(Guid userId, string mark)
    {
        var ids = new Dictionary<string, Guid>();
        Guid Id<T>() => ids[typeof(T).Name] = Guid.NewGuid();

        var muscle = _muscle ??= AddMuscle();
        using var db = _database.NewContextFor(userId);

        var user = db.Users.Single(account => account.Id == userId);
        user.Email = $"{mark}@example.test";
        user.PasswordHash = $"{mark}-PASSWORD-HASH";
        user.SecurityStamp = $"{mark}-SECURITY-STAMP";
        db.LoginSessions.Add(new LoginSession
        {
            Id = Guid.NewGuid(), UserId = userId, HeldTokenHash = $"{mark}-TOKEN-HASH",
            SecurityStamp = $"{mark}-SECURITY-STAMP", CreatedAtUtc = SignedInAt(mark),
            ExpiresAtUtc = SignedInAt(mark).AddDays(30)
        });

        var exercise = new Exercise
        {
            Id = Id<Exercise>(), Name = $"{mark}-exercise", Equipment = "Barbell", IsCustom = true,
            CreatedByUserId = userId
        };
        db.Add(exercise);
        ids[nameof(ExerciseMuscle)] = exercise.Id;
        db.Add(new ExerciseMuscle { ExerciseId = exercise.Id, MuscleGroupId = muscle });
        ids[nameof(Profile)] = userId;
        db.Add(new Profile
        {
            UserId = userId, DisplayName = $"{mark}-name", Age = 30,
            AvatarBytes = Encoding.ASCII.GetBytes($"{mark}-picture")
        });

        var mesocycle = new Mesocycle { Id = Id<Mesocycle>(), UserId = userId, Name = $"{mark}-block", Goal = Goal.Strength };
        var week = new TrainingWeek { Id = Id<TrainingWeek>(), MesocycleId = mesocycle.Id, WeekNumber = 1 };
        var session = new WorkoutSession
        {
            Id = Id<WorkoutSession>(), TrainingWeekId = week.Id, DayLabel = "A", Note = $"{mark}-note"
        };
        var plan = new ExercisePlan { Id = Id<ExercisePlan>(), WorkoutSessionId = session.Id, ExerciseId = exercise.Id, RepRangeMin = 5, RepRangeMax = 8 };
        db.AddRange(mesocycle, week, session, plan);
        db.Add(new SetLog { Id = Id<SetLog>(), ExercisePlanId = plan.Id, SetNumber = 1, WeightKg = 100, Reps = 5 });

        var macrocycle = new Macrocycle { Id = Id<Macrocycle>(), UserId = userId, Name = $"{mark}-plan" };
        db.Add(macrocycle);
        db.Add(new MacrocycleBlock
        {
            Id = Id<MacrocycleBlock>(), MacrocycleId = macrocycle.Id, MesocycleId = mesocycle.Id,
            TemplateKey = "full-body"
        });
        db.Add(new OneRepMaxRecord { Id = Id<OneRepMaxRecord>(), UserId = userId, ExerciseId = exercise.Id, ValueKg = 120 });
        db.Add(new UserExerciseSetting { Id = Id<UserExerciseSetting>(), UserId = userId, ExerciseId = exercise.Id, WeightStepKg = 2.5m });
        db.Add(new UserExerciseNote { Id = Id<UserExerciseNote>(), UserId = userId, ExerciseId = exercise.Id, Text = $"{mark}-exercise-note" });
        db.Add(new UserVolumeLandmark { Id = Id<UserVolumeLandmark>(), UserId = userId, MuscleGroupId = muscle, Mev = 8, Mav = 14, Mrv = 20 });
        db.Add(new VolumeLandmarkChange { Id = Id<VolumeLandmarkChange>(), TrainingWeekId = week.Id, MuscleGroupId = muscle });

        var template = new UserWorkoutTemplate { Id = Id<UserWorkoutTemplate>(), UserId = userId, Name = $"{mark}-template" };
        var day = new UserWorkoutTemplateDay { Id = Id<UserWorkoutTemplateDay>(), UserWorkoutTemplateId = template.Id, Name = "A" };
        db.AddRange(template, day);
        db.Add(new UserWorkoutTemplateExercise { Id = Id<UserWorkoutTemplateExercise>(), UserWorkoutTemplateDayId = day.Id, ExerciseId = exercise.Id, Sets = 3, RepRangeMin = 8, RepRangeMax = 12 });

        db.SaveChanges();
        return ids;
    }

    private Guid? _muscle;

    /// <summary>A different sign-in time for each account, the only thing that tells their sign-ins apart.</summary>
    private static DateTime SignedInAt(string mark) =>
        new(2026, mark == "mine" ? 3 : 7, 14, 9, 30, 0, DateTimeKind.Utc);

    private static string IdColumn(string table) => table switch
    {
        nameof(Profile) => nameof(Profile.UserId),
        nameof(ExerciseMuscle) => nameof(ExerciseMuscle.ExerciseId),
        _ => "Id"
    };

    private Guid AddMuscle()
    {
        using var db = _database.NewContext();
        var muscle = new MuscleGroup { Id = Guid.NewGuid(), Name = "Chest" };
        db.MuscleGroups.Add(muscle);
        db.SaveChanges();
        return muscle.Id;
    }

    private async Task<(JsonElement Root, string Text)> Export(Guid userId)
    {
        await using var db = _database.NewContextFor(userId);
        var controller = new DataExportController(new DataExportService(db, TimeProvider.System))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                        new[] { new System.Security.Claims.Claim("sub", userId.ToString()) }, "test"))
                }
            }
        };

        var file = Assert.IsType<FileContentResult>(await controller.Export(CancellationToken.None));

        Assert.Equal("strength-planner-podaci.json", file.FileDownloadName);
        Assert.Equal("application/json", file.ContentType);
        var text = Encoding.UTF8.GetString(file.FileContents);
        return (JsonDocument.Parse(text).RootElement, text);
    }

    /// <summary>The tables whose rows belong to somebody: those the model filters by owner.</summary>
    private IEnumerable<string> OwnedTables()
    {
        using var db = _database.NewContext();
        return db.Model.GetEntityTypes()
            .Where(entity => entity.GetDeclaredQueryFilters().Count > 0)
            .Select(entity => entity.ClrType.Name)
            .ToList();
    }

    [Fact]
    public async Task EveryTableWithTheLiftersData_IsInTheCopy_WithTheirRowsOnly()
    {
        var other = _database.AddUser();
        var mine = Seed(_database.UserId, "mine");
        var theirs = Seed(other, "theirs");

        var (export, text) = await Export(_database.UserId);

        var owned = OwnedTables().ToList();
        // Probni nalog mora da ima red u svakoj takvoj tabeli, inače test ne bi ništa dokazao.
        Assert.Equal(owned.Order(), mine.Keys.Order());
        foreach (var table in owned)
        {
            Assert.True(export.TryGetProperty(table, out var rows), $"{table} is missing from the export");
            var row = Assert.Single(rows.EnumerateArray());
            Assert.Equal(mine[table], row.GetProperty(IdColumn(table)).GetGuid());
        }

        Assert.DoesNotContain("theirs", text);
        foreach (var id in theirs.Values)
            Assert.DoesNotContain(id.ToString(), text);
    }

    [Fact]
    public async Task TheCopy_HoldsTheAccountAndItsContent_ButNothingThatSignsIn()
    {
        Seed(_database.UserId, "mine");

        var (export, text) = await Export(_database.UserId);

        Assert.Equal("mine@example.test", export.GetProperty("account").GetProperty("email").GetString());
        Assert.Single(export.GetProperty("signIns").EnumerateArray());
        Assert.Contains("mine-note", text);
        Assert.Contains("mine-exercise-note", text);
        Assert.Equal(
            "mine-picture",
            Encoding.ASCII.GetString(export.GetProperty("Profile")[0].GetProperty("AvatarBytes").GetBytesFromBase64()));
        Assert.Equal("Strength", export.GetProperty("Mesocycle")[0].GetProperty("Goal").GetString());
        Assert.Equal("Chest", export.GetProperty("muscleGroupNames")[0].GetProperty("name").GetString());
        Assert.DoesNotContain("PASSWORD-HASH", text);
        Assert.DoesNotContain("SECURITY-STAMP", text);
        Assert.DoesNotContain("TOKEN-HASH", text);
    }

    /// <summary>
    /// The account and the sign-ins have no ownership filter: only the conditions of their own queries keep
    /// another account's out. Both accounts are exported, so no row order can satisfy this by chance.
    /// </summary>
    [Fact]
    public async Task TheAccountAndItsSignIns_AreThoseOfTheRequestingAccount()
    {
        var other = _database.AddUser();
        Seed(_database.UserId, "mine");
        Seed(other, "theirs");

        foreach (var (userId, mark) in new[] { (_database.UserId, "mine"), (other, "theirs") })
        {
            var (export, _) = await Export(userId);

            Assert.Equal(userId, export.GetProperty("account").GetProperty("id").GetGuid());
            var signIn = Assert.Single(export.GetProperty("signIns").EnumerateArray());
            Assert.Equal(SignedInAt(mark), signIn.GetProperty("createdAtUtc").GetDateTime());
        }
    }

    /// <summary>
    /// Every query names the requested account on top of the ownership filters. Asked for another account
    /// while signed in as this one, the two conditions agree on nobody, so no filtered table gives a row; a
    /// query without its own condition would give this account's rows.
    /// </summary>
    [Fact]
    public async Task TheQueries_NameTheRequestedAccount_OnTopOfTheFilters()
    {
        var other = _database.AddUser();
        Seed(_database.UserId, "mine");
        Seed(other, "theirs");

        await using var db = _database.NewContextFor(_database.UserId);
        var export = await new DataExportService(db, TimeProvider.System).ExportAsync(other);

        foreach (var table in OwnedTables())
            Assert.Empty((System.Collections.ICollection)export[table]);
        Assert.DoesNotContain("mine-exercise", JsonSerializer.Serialize(export["exerciseNames"]));
    }

    /// <summary>The columns of the account and of a sign-in that are not in the copy, each with the reason.</summary>
    private static readonly Dictionary<Type, Dictionary<string, string>> LeftOut = new()
    {
        [typeof(ApplicationUser)] = new()
        {
            [nameof(ApplicationUser.UserName)] = "the address again",
            [nameof(ApplicationUser.NormalizedUserName)] = "the address in capitals",
            [nameof(ApplicationUser.NormalizedEmail)] = "the address in capitals",
            [nameof(ApplicationUser.PasswordHash)] = "checks a sign-in",
            [nameof(ApplicationUser.SecurityStamp)] = "checks a sign-in",
            [nameof(ApplicationUser.ConcurrencyStamp)] = "guards against two writes at once",
            [nameof(ApplicationUser.AccessFailedCount)] = "state of the guard against password guessing",
            [nameof(ApplicationUser.LockoutEnabled)] = "state of the guard against password guessing",
            [nameof(ApplicationUser.LockoutEnd)] = "state of the guard against password guessing",
            [nameof(ApplicationUser.PhoneNumber)] = "the app does not use it",
            [nameof(ApplicationUser.PhoneNumberConfirmed)] = "the app does not use it",
            [nameof(ApplicationUser.TwoFactorEnabled)] = "the app does not use it"
        },
        [typeof(LoginSession)] = new()
        {
            [nameof(LoginSession.Id)] = "internal identifier",
            [nameof(LoginSession.UserId)] = "the account the copy is of",
            [nameof(LoginSession.HeldTokenHash)] = "checks a sign-in",
            [nameof(LoginSession.IssuedTokenHash)] = "checks a sign-in",
            [nameof(LoginSession.SecurityStamp)] = "checks a sign-in"
        }
    };

    /// <summary>
    /// The account and the sign-ins are chosen field by field, so a column added to them later reaches the
    /// copy only if somebody adds it. Each column is either in the copy or named as left out.
    /// </summary>
    [Theory]
    [InlineData(typeof(ApplicationUser), "account")]
    [InlineData(typeof(LoginSession), "signIns")]
    public async Task EveryColumn_IsInTheCopy_OrNamedAsLeftOut(Type entity, string section)
    {
        Seed(_database.UserId, "mine");

        var (export, _) = await Export(_database.UserId);

        var found = export.GetProperty(section);
        var exported = (found.ValueKind == JsonValueKind.Array ? found[0] : found)
            .EnumerateObject().Select(field => field.Name);
        await using var db = _database.NewContext();
        var columns = db.Model.FindEntityType(entity)!.GetProperties().Select(property => property.Name).ToList();

        Assert.Equal(
            columns.Except(LeftOut[entity].Keys).Select(JsonNamingPolicy.CamelCase.ConvertName).Order(),
            exported.Order());
        // Ime koje više nije kolona bi kasnije moglo slučajno da opravda neku drugu.
        Assert.Empty(LeftOut[entity].Keys.Except(columns));
    }

    /// <summary>The tables without an ownership filter, each with how the copy treats it.</summary>
    private static readonly Dictionary<Type, string> Unfiltered = new()
    {
        [typeof(ApplicationUser)] = "the account section",
        [typeof(LoginSession)] = "the signIns section",
        [typeof(IdentityUserPasskey<Guid>)] = "the passkeys section",
        [typeof(IdentityPasskeyData)] = "the passkeys section: part of a passkey",
        [typeof(MuscleGroup)] = "shared names",
        [typeof(VolumeLandmark)] = "shared starting values",
        [typeof(IdentityRole<Guid>)] = "Identity table the app writes nothing into",
        [typeof(IdentityRoleClaim<Guid>)] = "Identity table the app writes nothing into",
        [typeof(IdentityUserClaim<Guid>)] = "Identity table the app writes nothing into",
        [typeof(IdentityUserLogin<Guid>)] = "Identity table the app writes nothing into",
        [typeof(IdentityUserRole<Guid>)] = "Identity table the app writes nothing into",
        [typeof(IdentityUserToken<Guid>)] = "Identity table the app writes nothing into"
    };

    /// <summary>
    /// <see cref="EveryTableWithTheLiftersData_IsInTheCopy_WithTheirRowsOnly"/> finds a table by its filter,
    /// so a table added without one has to be named here, which is when somebody decides where it goes.
    /// </summary>
    [Fact]
    public void EveryTable_IsFilteredByOwner_OrNamedWithTheReason()
    {
        using var db = _database.NewContext();
        var unfiltered = db.Model.GetEntityTypes()
            .Where(entity => entity.GetDeclaredQueryFilters().Count == 0)
            .Select(entity => entity.ClrType);

        Assert.Equal(
            Unfiltered.Keys.OrderBy(type => type.ToString()),
            unfiltered.OrderBy(type => type.ToString()));
    }

    [Fact]
    public async Task AnUnknownAccount_IsRefused()
    {
        await using var db = _database.NewContext();

        await Assert.ThrowsAsync<AuthException>(
            () => new DataExportService(db, TimeProvider.System).ExportAsync(Guid.NewGuid()));
    }

    [Fact]
    public void TheExport_RequiresSignIn_AndIsRateLimited()
    {
        var method = typeof(DataExportController).GetMethod(nameof(DataExportController.Export))!;

        Assert.True(typeof(AuthorizedControllerBase).IsAssignableFrom(typeof(DataExportController)));
        Assert.Empty(method.GetCustomAttributes<Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute>());
        Assert.Equal("auth", method.GetCustomAttribute<EnableRateLimitingAttribute>()?.PolicyName);
    }
}
