using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StrengthPlanner.Application.DTOs.Templates;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Templates;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// Izmena ličnog šablona nije radila od uvođenja šablona: novi dani su dodavani u praćeni
/// šablon sa već dodeljenim ključem, pa ih je EF pokušavao da ažurira umesto da upiše, i
/// svako „Sačuvaj šablon" posle „Izmeni" vraćalo je grešku servera. Nijedan test nije zvao
/// <c>UpdateAsync</c>. Svaki poziv ovde ide kroz svoj kontekst, kao zaseban zahtev.
/// </summary>
public class CustomTemplateServiceTests
{
    private readonly record struct Exercises(Guid Bench, Guid Squat, Guid Raise);

    [Fact]
    public async Task Update_WithTheSameContent_Succeeds()
    {
        using var database = new SqliteDatabase();
        var exercises = AddExercises(database);
        var request = Request("Moj šablon", Day("Dan 1", Item(exercises.Bench, 3, 6, 8)));
        var created = await CreateAsync(database, request);

        var updated = await UpdateAsync(database, created.Id, request);

        Assert.Equal(created.Id, updated.Id);
        Assert.Equal(created.Key, updated.Key);
        AssertContent(request, updated);
        AssertContent(request, await ReadAsync(database, created.Id));
    }

    /// <summary>
    /// Dani i vežbe se zamenjuju u celosti: posle izmene postoji tačno ono što je poslato, a
    /// stari redovi ne ostaju u bazi.
    /// </summary>
    [Fact]
    public async Task Update_ReplacesDaysAndExercises_AndLeavesNoOldRows()
    {
        using var database = new SqliteDatabase();
        var exercises = AddExercises(database);
        var created = await CreateAsync(database, Request(
            "Moj šablon",
            Day("Dan 1", Item(exercises.Bench, 3, 6, 8), Item(exercises.Raise, 4, 12, 20)),
            Day("Dan 2", Item(exercises.Squat, 5, 5, 5))));

        var changed = Request(
            "Novo ime",
            Day("Noge", Item(exercises.Squat, 4, 3, 6)),
            Day("Dan 1", Item(exercises.Raise, 2, 10, 15), Item(exercises.Bench, 6, 5, 5)),
            Day("Treći dan", Item(exercises.Bench, 2, 8, 12)));

        AssertContent(changed, await UpdateAsync(database, created.Id, changed));
        AssertContent(changed, await ReadAsync(database, created.Id));

        await using var db = database.NewContext();
        Assert.Equal(1, await db.UserWorkoutTemplates.CountAsync());
        Assert.Equal(3, await db.UserWorkoutTemplateDays.CountAsync());
        Assert.Equal(4, await db.UserWorkoutTemplateDays.SelectMany(day => day.Exercises).CountAsync());
    }

    [Fact]
    public async Task Update_CanBeRepeated_AndCanShrinkTheTemplate()
    {
        using var database = new SqliteDatabase();
        var exercises = AddExercises(database);
        var created = await CreateAsync(database, Request("Moj šablon", Day("Dan 1", Item(exercises.Bench, 3, 6, 8))));

        await UpdateAsync(database, created.Id, Request(
            "Moj šablon",
            Day("Dan 1", Item(exercises.Bench, 3, 6, 8), Item(exercises.Squat, 3, 6, 8)),
            Day("Dan 2", Item(exercises.Raise, 3, 10, 20))));
        var last = Request("Moj šablon", Day("Dan 2", Item(exercises.Raise, 5, 10, 15)));
        await UpdateAsync(database, created.Id, last);

        AssertContent(last, await ReadAsync(database, created.Id));

        await using var db = database.NewContext();
        Assert.Equal(1, await db.UserWorkoutTemplateDays.CountAsync());
        Assert.Equal(1, await db.UserWorkoutTemplateDays.SelectMany(day => day.Exercises).CountAsync());
    }

    [Fact]
    public async Task Update_RefusedByValidation_LeavesTheTemplateAsItWas()
    {
        using var database = new SqliteDatabase();
        var exercises = AddExercises(database);
        var original = Request("Moj šablon", Day("Dan 1", Item(exercises.Bench, 3, 6, 8)));
        var created = await CreateAsync(database, original);

        await Assert.ThrowsAsync<MesocycleGenerationException>(() => UpdateAsync(
            database,
            created.Id,
            Request("Drugo ime", Day("Dan 1", Item(exercises.Bench, 3, 8, 6)))));

        AssertContent(original, await ReadAsync(database, created.Id));
    }

    [Fact]
    public async Task Update_OfSomeoneElsesTemplate_IsRefused()
    {
        using var database = new SqliteDatabase();
        var exercises = AddExercises(database);
        var original = Request("Moj šablon", Day("Dan 1", Item(exercises.Bench, 3, 6, 8)));
        var created = await CreateAsync(database, original);
        var stranger = database.AddUser();

        await using (var db = database.NewContextFor(stranger))
        {
            await Assert.ThrowsAsync<MesocycleGenerationException>(() => new CustomTemplateService(db)
                .UpdateAsync(stranger, created.Id, Request("Tuđe", Day("Dan 1", Item(exercises.Squat, 3, 6, 8)))));
        }

        AssertContent(original, await ReadAsync(database, created.Id));
    }

    /// <summary>Ručno sastavljen zahtev sme da nosi null u spisku; to je odbijanje, ne pad servera.</summary>
    [Fact]
    public async Task Save_WithAnEmptyDayOrExercise_IsRefused()
    {
        using var database = new SqliteDatabase();
        var exercises = AddExercises(database);
        var original = Request("Moj šablon", Day("Dan 1", Item(exercises.Bench, 3, 6, 8)));
        var created = await CreateAsync(database, original);
        SaveCustomTemplateRequest[] broken =
        [
            // U zagradama, jer bi goli null bio ceo spisak, a ne jedna prazna stavka.
            Request("Prazan dan", [null!]),
            Request("Prazna vežba", Day("Dan 1", [null!]))
        ];

        foreach (var request in broken)
        {
            await Assert.ThrowsAsync<MesocycleGenerationException>(() => CreateAsync(database, request));
            await Assert.ThrowsAsync<MesocycleGenerationException>(
                () => UpdateAsync(database, created.Id, request));
        }

        AssertContent(original, await ReadAsync(database, created.Id));
    }

    [Fact]
    public async Task Delete_OfATemplateAWaitingBlockOfTheActivePlanUses_IsRefused()
    {
        using var database = new SqliteDatabase();
        var exercises = AddExercises(database);
        var created = await CreateAsync(database, Request("Moj šablon", Day("Dan 1", Item(exercises.Bench, 3, 6, 8))));
        await AddPlanWaitingOnAsync(database, created.Key, isActive: true);

        await Assert.ThrowsAsync<MesocycleGenerationException>(() => DeleteAsync(database, created.Id));

        AssertContent(
            Request("Moj šablon", Day("Dan 1", Item(exercises.Bench, 3, 6, 8))),
            await ReadAsync(database, created.Id));
    }

    /// <summary>
    /// Nov plan povlači prethodni. Njegov blok se nikad ne generiše, a ekran ga ne prikazuje, pa
    /// bi šablon koji on čeka bio neobrisiv zauvek.
    /// </summary>
    [Fact]
    public async Task Delete_OfATemplateOnlyARetiredPlanWaitsOn_Succeeds()
    {
        using var database = new SqliteDatabase();
        var exercises = AddExercises(database);
        var created = await CreateAsync(database, Request("Moj šablon", Day("Dan 1", Item(exercises.Bench, 3, 6, 8))));
        await AddPlanWaitingOnAsync(database, created.Key, isActive: false);

        await DeleteAsync(database, created.Id);

        await using var db = database.NewContext();
        Assert.Equal(0, await db.UserWorkoutTemplates.CountAsync());
        Assert.Equal(0, await db.UserWorkoutTemplateDays.CountAsync());
        // Povučen plan ostaje kakav je bio.
        Assert.Equal(created.Key, (await db.MacrocycleBlocks.SingleAsync()).TemplateKey);
    }

    /// <summary>
    /// Dva uređaja čuvaju isti šablon: drugi je pročitao redove pre nego što ih je prvi zamenio.
    /// Pre je to bila greška servera; sada je sukob, a u bazi ostaje cela verzija onog koji je
    /// stigao prvi.
    /// </summary>
    [Fact]
    public async Task Update_OvertakenByAnotherUpdate_Conflicts_AndKeepsTheOtherVersion()
    {
        using var database = new SqliteDatabase();
        var exercises = AddExercises(database);
        var created = await CreateAsync(database, Request("Moj šablon", Day("Dan 1", Item(exercises.Bench, 3, 6, 8))));
        var first = Request("Prvi", Day("Noge", Item(exercises.Squat, 4, 3, 6)));
        var second = Request("Drugi", Day("Ramena", Item(exercises.Raise, 5, 10, 15)));

        await using var db = database.NewContext(new BeforeWriting(() => UpdateAsync(database, created.Id, first)));
        var error = await Assert.ThrowsAsync<TrainingLogException>(
            () => new CustomTemplateService(db).UpdateAsync(database.UserId, created.Id, second));

        Assert.Equal(TrainingLogErrorType.Conflict, error.ErrorType);
        AssertContent(first, await ReadAsync(database, created.Id));
        await AssertRowsAsync(database, templates: 1, days: 1, exercises: 1);
    }

    /// <summary>
    /// Opseg se ranije proveravao pre brave, pa je izmena tipa vežbe između provere i upisa ostavljala složenu vežbu sa
    /// opsegom izolacije.
    /// </summary>
    [Fact]
    public async Task Update_ChecksTheRangeAgainstTheTypeTheExerciseHasUnderTheLock()
    {
        using var database = new SqliteDatabase();
        var exercises = AddExercises(database);
        var original = Request("Moj šablon", Day("Dan 1", Item(exercises.Bench, 3, 6, 8)));
        var created = await CreateAsync(database, original);

        await using var db = database.NewContext(new BeforeWriting(async () =>
        {
            await using var other = database.NewContext();
            await other.Exercises
                .Where(exercise => exercise.Id == exercises.Raise)
                .ExecuteUpdateAsync(setters => setters.SetProperty(exercise => exercise.Type, ExerciseType.Compound));
        }));
        await Assert.ThrowsAsync<MesocycleGenerationException>(() => new CustomTemplateService(db)
            .UpdateAsync(database.UserId, created.Id, Request("Novo", Day("Ramena", Item(exercises.Raise, 3, 10, 20)))));

        AssertContent(original, await ReadAsync(database, created.Id));
    }

    [Fact]
    public async Task Update_OfATemplateDeletedMeanwhile_Conflicts_AndBringsNothingBack()
    {
        using var database = new SqliteDatabase();
        var exercises = AddExercises(database);
        var created = await CreateAsync(database, Request("Moj šablon", Day("Dan 1", Item(exercises.Bench, 3, 6, 8))));

        await using var db = database.NewContext(new BeforeWriting(() => DeleteAsync(database, created.Id)));
        var error = await Assert.ThrowsAsync<TrainingLogException>(() => new CustomTemplateService(db)
            .UpdateAsync(database.UserId, created.Id, Request("Novo", Day("Noge", Item(exercises.Squat, 4, 3, 6)))));

        Assert.Equal(TrainingLogErrorType.Conflict, error.ErrorType);
        await AssertRowsAsync(database, templates: 0, days: 0, exercises: 0);
    }

    /// <summary>
    /// Brisanje čita šablon tek pošto zaključa nalog, pa drugi zahtev koji je obrisao isti šablon pre zaključavanja
    /// ne ostavlja zastareo red: odgovor je „nema šta da se obriše", ne sukob. (Pre zaključavanja nalaza je bilo
    /// između čitanja i upisa, i tada je odgovor bio sukob.)
    /// </summary>
    [Fact]
    public async Task Delete_OfATemplateDeletedMeanwhile_IsNotFound()
    {
        using var database = new SqliteDatabase();
        var exercises = AddExercises(database);
        var created = await CreateAsync(database, Request("Moj šablon", Day("Dan 1", Item(exercises.Bench, 3, 6, 8))));

        await using var db = database.NewContext(new BeforeWriting(() => DeleteAsync(database, created.Id)));
        var error = await Assert.ThrowsAsync<TrainingLogException>(
            () => new CustomTemplateService(db).DeleteAsync(database.UserId, created.Id));

        Assert.Equal(TrainingLogErrorType.NotFound, error.ErrorType);
        await AssertRowsAsync(database, templates: 0, days: 0, exercises: 0);
    }

    /// <summary>
    /// Upis koji ne zaključava nalog (zaštita ostaje za slučaj da neka radnja to ne uradi) može da zatekne šablon obrisan: neko ga je obrisao
    /// posle čitanja a pre upisa. Upis tada ne nađe svoj red i odgovor je sukob, ne greška servera.
    /// </summary>
    [Fact]
    public async Task Delete_OfATemplateDeletedBetweenTheReadAndTheSave_Conflicts()
    {
        using var database = new SqliteDatabase();
        var exercises = AddExercises(database);
        var created = await CreateAsync(database, Request("Moj šablon", Day("Dan 1", Item(exercises.Bench, 3, 6, 8))));

        await using var db = database.NewContext(
            new BeforeWriting(() => DeleteRowAsync(database, created.Id), onlyWhenSaving: true));
        var error = await Assert.ThrowsAsync<TrainingLogException>(
            () => new CustomTemplateService(db).DeleteAsync(database.UserId, created.Id));

        // Redovi se ne broje: testovi dele jednu vezu, pa brisanje "drugog zahteva" pripada istoj transakciji i
        // poništava se zajedno sa njom.
        Assert.Equal(TrainingLogErrorType.Conflict, error.ErrorType);
    }

    /// <summary>
    /// Spisak na drugom uređaju još prikazuje obrisan šablon. Odgovor mora da se razlikuje od
    /// odbijenog brisanja, jer ekran na njega ne sme da kaže da šablon čeka blok plana.
    /// </summary>
    [Fact]
    public async Task Delete_OfATemplateThatIsAlreadyGone_IsNotFound()
    {
        using var database = new SqliteDatabase();
        var exercises = AddExercises(database);
        var created = await CreateAsync(database, Request("Moj šablon", Day("Dan 1", Item(exercises.Bench, 3, 6, 8))));
        await DeleteAsync(database, created.Id);

        var error = await Assert.ThrowsAsync<TrainingLogException>(() => DeleteAsync(database, created.Id));

        Assert.Equal(TrainingLogErrorType.NotFound, error.ErrorType);
    }

    /// <summary>
    /// Brisanje reda mimo servisa: servis bi otvorio svoju transakciju, a SQLite ne podržava ugnežđene nad istom
    /// vezom, koju testovi dele.
    /// </summary>
    private static async Task DeleteRowAsync(SqliteDatabase database, Guid templateId)
    {
        await using var db = database.NewContext();
        await db.UserWorkoutTemplates.Where(template => template.Id == templateId).ExecuteDeleteAsync();
    }

    private static async Task AssertRowsAsync(SqliteDatabase database, int templates, int days, int exercises)
    {
        await using var db = database.NewContext();
        Assert.Equal(templates, await db.UserWorkoutTemplates.CountAsync());
        Assert.Equal(days, await db.UserWorkoutTemplateDays.CountAsync());
        Assert.Equal(exercises, await db.UserWorkoutTemplateExercises.CountAsync());
    }

    /// <summary>
    /// Redosled upisa pri izmeni: nalog, pa red samog šablona, tek onda dani. Na PostgreSQL-u od toga
    /// zavisi da istovremeno brisanje i izmena ne završe zastojem; SQLite zastoj ne ume da pokaže,
    /// pa test drži redosled.
    /// </summary>
    [Fact]
    public async Task Update_LocksTheAccount_ThenTheTemplateRow_BeforeItWritesAnythingElse()
    {
        using var database = new SqliteDatabase();
        var exercises = AddExercises(database);
        var request = Request("Moj šablon", Day("Dan 1", Item(exercises.Bench, 3, 6, 8)));
        var created = await CreateAsync(database, request);
        var writes = new RecordedWrites();

        await using var db = database.NewContext(writes);
        await new CustomTemplateService(db).UpdateAsync(database.UserId, created.Id, request);

        Assert.StartsWith("UPDATE \"AspNetUsers\"", writes.All[0].Text.TrimStart());
        Assert.StartsWith("UPDATE \"UserWorkoutTemplates\"", writes.All[1].Text.TrimStart());
        Assert.All(writes.All.Take(2), write => Assert.True(write.InTransaction));
    }

    /// <summary>
    /// Drugi zahtev koji se desi između čitanja i upisa, jednom: pre nego što prvi otvori
    /// transakciju, odnosno pre čuvanja ako je i ne otvara.
    /// </summary>
    private sealed class BeforeWriting(Func<Task> otherRequest, bool onlyWhenSaving = false)
        : SaveChangesInterceptor, IDbTransactionInterceptor
    {
        private bool _done;

        public async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection,
            TransactionStartingEventData eventData,
            InterceptionResult<DbTransaction> result,
            CancellationToken cancellationToken = default)
        {
            if (!onlyWhenSaving)
            {
                await RunOnceAsync();
            }

            return result;
        }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            await RunOnceAsync();
            return result;
        }

        private async Task RunOnceAsync()
        {
            if (!_done)
            {
                _done = true;
                await otherRequest();
            }
        }
    }

    private sealed class RecordedWrites : DbCommandInterceptor
    {
        public List<(string Text, bool InTransaction)> All { get; } = new();

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            All.Add((command.CommandText, command.Transaction is not null));
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private static async Task AddPlanWaitingOnAsync(SqliteDatabase database, string templateKey, bool isActive)
    {
        await using var db = database.NewContext();
        db.Macrocycles.Add(new Macrocycle
        {
            Id = Guid.NewGuid(),
            UserId = database.UserId,
            Name = "Plan",
            StartDate = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc),
            IsActive = isActive,
            Blocks =
            [
                new MacrocycleBlock
                {
                    Id = Guid.NewGuid(),
                    Order = 1,
                    Goal = Goal.Hypertrophy,
                    TemplateKey = templateKey
                }
            ]
        });
        await db.SaveChangesAsync();
    }

    private static async Task DeleteAsync(SqliteDatabase database, Guid templateId)
    {
        await using var db = database.NewContext();
        await new CustomTemplateService(db).DeleteAsync(database.UserId, templateId);
    }

    private static Exercises AddExercises(SqliteDatabase database) => new(
        database.AddExercise("Bench Press"),
        database.AddExercise("Back Squat"),
        database.AddExercise("Lateral Raise", ExerciseType.Isolation, "Dumbbell"));

    private static async Task<CustomTemplateDto> CreateAsync(
        SqliteDatabase database,
        SaveCustomTemplateRequest request)
    {
        await using var db = database.NewContext();
        return await new CustomTemplateService(db).CreateAsync(database.UserId, request);
    }

    private static async Task<CustomTemplateDto> UpdateAsync(
        SqliteDatabase database,
        Guid templateId,
        SaveCustomTemplateRequest request)
    {
        await using var db = database.NewContext();
        return await new CustomTemplateService(db).UpdateAsync(database.UserId, templateId, request);
    }

    private static async Task<CustomTemplateDto> ReadAsync(SqliteDatabase database, Guid templateId)
    {
        await using var db = database.NewContext();
        return await new CustomTemplateService(db).GetByIdAsync(database.UserId, templateId);
    }

    private static void AssertContent(SaveCustomTemplateRequest expected, CustomTemplateDto actual)
    {
        Assert.Equal(expected.Name, actual.Name);
        Assert.Equal(
            Lines(expected.Days.Select(day => (day.Name, day.Exercises.Select(exercise =>
                (exercise.ExerciseId, exercise.Sets, exercise.RepRangeMin, exercise.RepRangeMax))))),
            Lines(actual.Days.Select(day => (day.Name, day.Exercises.Select(exercise =>
                (exercise.ExerciseId, exercise.Sets, exercise.RepRangeMin, exercise.RepRangeMax))))));
    }

    /// <summary>Jedan red po vežbi, redom kojim stoje, pa poređenje hvata i pogrešan redosled.</summary>
    private static List<string> Lines(
        IEnumerable<(string Day, IEnumerable<(Guid Id, int Sets, int Min, int Max)> Exercises)> days) =>
        days
            .SelectMany((day, dayIndex) => day.Exercises.Select(exercise =>
                $"{dayIndex} {day.Day}: {exercise.Id} {exercise.Sets}x{exercise.Min}-{exercise.Max}"))
            .ToList();

    private static SaveCustomTemplateRequest Request(string name, params SaveCustomTemplateDayDto[] days) =>
        new() { Name = name, Days = [.. days] };

    private static SaveCustomTemplateDayDto Day(string name, params SaveCustomTemplateExerciseDto[] exercises) =>
        new() { Name = name, Exercises = [.. exercises] };

    private static SaveCustomTemplateExerciseDto Item(Guid exerciseId, int sets, int min, int max) =>
        new() { ExerciseId = exerciseId, Sets = sets, RepRangeMin = min, RepRangeMax = max };
}
