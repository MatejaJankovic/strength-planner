using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.DTOs.Templates;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Application.Templates;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.Templates;

/// <inheritdoc />
public class CustomTemplateService : ICustomTemplateService
{
    private readonly AppDbContext _db;

    public CustomTemplateService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<CustomTemplateDto>> GetAllAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var templates = await QueryFor(userId)
            .OrderBy(template => template.Name)
            .ToListAsync(cancellationToken);

        return templates.Select(ToDto).ToList();
    }

    public async Task<CustomTemplateDto> GetByIdAsync(
        Guid userId,
        Guid templateId,
        CancellationToken cancellationToken = default)
    {
        var template = await QueryFor(userId)
            .FirstOrDefaultAsync(template => template.Id == templateId, cancellationToken)
            ?? throw new MesocycleGenerationException("Šablon ne postoji.");

        return ToDto(template);
    }

    public async Task<CustomTemplateDto> CreateAsync(
        Guid userId,
        SaveCustomTemplateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        // Granica od dvadeset šablona se proverava brojanjem, pa dva zahteva uporedo prođu oba. Pod
        // zaključavanjem naloga drugi čeka, pa broji i ono što je prvi upisao.
        await AccountTrainingLock.AcquireAsync(_db, userId, cancellationToken);

        var count = await _db.UserWorkoutTemplates
            .CountAsync(template => template.UserId == userId, cancellationToken);

        if (count >= TrainingConstants.MaxTemplatesPerUser)
        {
            throw new MesocycleGenerationException(
                $"Više od {TrainingConstants.MaxTemplatesPerUser} ličnih šablona nije dozvoljeno. "
                + "Obriši neki pa pokušaj ponovo.");
        }

        var name = await ValidateAsync(userId, request, cancellationToken);

        var template = new UserWorkoutTemplate
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = name,
            CreatedAt = DateTime.UtcNow
        };

        FillDays(template, request);

        _db.UserWorkoutTemplates.Add(template);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await GetByIdAsync(userId, template.Id, cancellationToken);
    }

    public async Task<CustomTemplateDto> UpdateAsync(
        Guid userId,
        Guid templateId,
        SaveCustomTemplateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var template = await _db.UserWorkoutTemplates
            .Include(template => template.Days)
                .ThenInclude(day => day.Exercises)
            .FirstOrDefaultAsync(
                template => template.Id == templateId && template.UserId == userId,
                cancellationToken)
            ?? throw new MesocycleGenerationException("Šablon ne postoji.");

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        // Nalog pa šablon, istim redom kao pri brisanju. Provera opsega čita tip vežbe, a tip sopstvene vežbe se
        // menja samo dok ona nije ni u jednom šablonu: bez brave bi izmena vežbe i ova izmena jedna drugu
        // propustile, i u šablonu bi ostala složena vežba sa opsegom izolacije.
        await AccountTrainingLock.AcquireAsync(_db, userId, cancellationToken);

        // Red šablona se zaključava pre bilo kog upisa, izmenom koja ništa ne menja. Bez toga
        // brisanje istog šablona i ova izmena drže po red koji onom drugom treba (brisanje
        // šablon pa dane, izmena dane pa šablon), i baza jedno prekine kao zastoj.
        var stillThere = await _db.UserWorkoutTemplates
            .Where(candidate => candidate.Id == templateId && candidate.UserId == userId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(candidate => candidate.Name, candidate => candidate.Name),
                cancellationToken);

        if (stillThere == 0)
        {
            throw Clash();
        }

        template.Name = await ValidateAsync(userId, request, cancellationToken);

        // Dani se zamenjuju u celosti. Spajanje po rednom broju bi štedelo par redova, a
        // koštalo bi tačnosti: izmena reda vežbi bi ostavila stare veze i menjala značenje
        // rednog broja.
        _db.UserWorkoutTemplateDays.RemoveRange(template.Days);
        template.Days.Clear();
        FillDays(template, request);

        // Mora izričito: novi dani već nose ključ, pa bi ih EF, nađene samo preko praćenog
        // šablona, uzeo za postojeće redove i pokušao da ih ažurira umesto da ih upiše.
        _db.UserWorkoutTemplateDays.AddRange(template.Days);

        await SaveOrReportClashAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await GetByIdAsync(userId, template.Id, cancellationToken);
    }

    public async Task DeleteAsync(
        Guid userId,
        Guid templateId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        // Isto zaključavanje kao pri pravljenju plana: plan koji bira ovaj šablon i njegovo brisanje
        // ne mogu da se mimoiđu. Šablon se čita tek posle njega.
        await AccountTrainingLock.AcquireAsync(_db, userId, cancellationToken);

        var template = await _db.UserWorkoutTemplates
            .FirstOrDefaultAsync(
                template => template.Id == templateId && template.UserId == userId,
                cancellationToken)
            // Nije odbijanje radnje nego odgovor da nema šta da se obriše: ekran po tome zna da
            // spisak koji prikazuje više ne važi.
            ?? throw new TrainingLogException(TrainingLogErrorType.NotFound, "Šablon ne postoji.");

        // Već generisan mezociklus ne zavisi od šablona - vežbe su prepisane u plan. Blok
        // aktivnog plana koji tek čeka svoj red zavisi, jer se generiše iz ključa tek tada.
        // Povučen plan se ne nastavlja i ne vidi se u aplikaciji, pa ne sme da drži šablon.
        var key = CustomTemplateKey.For(templateId);
        var isWaitedOn = await _db.MacrocycleBlocks
            .AnyAsync(
                block => block.TemplateKey == key
                         && block.MesocycleId == null
                         && block.Macrocycle.IsActive
                         && block.Macrocycle.UserId == userId,
                cancellationToken);

        if (isWaitedOn)
        {
            throw new MesocycleGenerationException(
                "Šablon koristi blok dugoročnog plana koji još nije generisan. "
                + "Obriši taj plan ili sačekaj da blok bude odrađen.");
        }

        _db.UserWorkoutTemplates.Remove(template);
        await SaveOrReportClashAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// Izmena i brisanje upisuju na osnovu redova koje su pročitali. Ako ih je drugi zahtev u
    /// međuvremenu zamenio ili obrisao, upis ne nađe svoj red i ceo se poništava: to je sukob
    /// koji korisnik može da reši ponovnim pokušajem, a ne greška servera.
    /// </summary>
    private async Task SaveOrReportClashAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Clash();
        }
    }

    private static TrainingLogException Clash() =>
        new(TrainingLogErrorType.Conflict, "Šablon je u međuvremenu izmenjen ili obrisan.");

    private IQueryable<UserWorkoutTemplate> QueryFor(Guid userId)
    {
        return _db.UserWorkoutTemplates
            .AsNoTracking()
            .Include(template => template.Days)
                .ThenInclude(day => day.Exercises)
                    .ThenInclude(exercise => exercise.Exercise)
            .Where(template => template.UserId == userId);
    }

    /// <summary>
    /// Provere koje anotacije na DTO-u ne mogu: da vežbe postoje i da su dostupne baš ovom
    /// korisniku, da donja granica opsega nije iznad gornje, i da složena vežba ne ide preko
    /// 12 ponavljanja - izolacija sme do 20, a tip se zna tek iz baze.
    /// </summary>
    private async Task<string> ValidateAsync(
        Guid userId,
        SaveCustomTemplateRequest request,
        CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (name.Length == 0)
        {
            throw new MesocycleGenerationException("Unesi naziv šablona.");
        }

        // Anotacije na DTO-u propuštaju null kao stavku spiska.
        if (request.Days.Any(day => day is null || day.Exercises.Any(exercise => exercise is null)))
        {
            throw new MesocycleGenerationException("Šablon sadrži prazan dan ili praznu vežbu.");
        }

        foreach (var day in request.Days)
        {
            if (day.Name.Trim().Length == 0)
            {
                throw new MesocycleGenerationException("Svaki dan mora da ima naziv.");
            }

            foreach (var exercise in day.Exercises)
            {
                if (exercise.RepRangeMin > exercise.RepRangeMax)
                {
                    throw new MesocycleGenerationException(
                        "Donja granica ponavljanja ne sme da bude veća od gornje.");
                }

                if (exercise.SecondsMin > exercise.SecondsMax)
                {
                    throw new MesocycleGenerationException(
                        "Donja granica trajanja ne sme da bude veća od gornje.");
                }
            }

            // Ista vežba dvaput u istom danu nije samo neuredna. Automatski deload izvodi
            // polazni broj serija po paru (naziv dana, vežba) i uzima prvi pogodak, pa bi
            // drugi unos dobio tuđu vrednost.
            var duplicateExercise = day.Exercises
                .GroupBy(exercise => exercise.ExerciseId)
                .Any(group => group.Count() > 1);

            if (duplicateExercise)
            {
                throw new MesocycleGenerationException(
                    $"Dan \"{day.Name.Trim()}\" sadrži istu vežbu dvaput.");
            }
        }

        // Naziv dana postaje DayLabel treninga, a deload po njemu prepoznaje dan. Dva dana
        // istog naziva bi značila da se polazni broj serija čita iz pogrešnog treninga.
        var duplicateDay = request.Days
            .GroupBy(day => day.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);

        if (duplicateDay is not null)
        {
            throw new MesocycleGenerationException(
                $"Dva dana nose isti naziv (\"{duplicateDay.Key}\"). Nazivi dana moraju da se razlikuju.");
        }

        var exerciseIds = request.Days
            .SelectMany(day => day.Exercises)
            .Select(exercise => exercise.ExerciseId)
            .Distinct()
            .ToList();

        // Filter vlasništva nad Exercise već propušta samo sistemske vežbe i one koje je
        // ovaj korisnik napravio, pa tuđa custom vežba ovde ispadne kao nepostojeća.
        var found = await _db.Exercises
            .Where(exercise => exerciseIds.Contains(exercise.Id))
            .Select(exercise => new { exercise.Id, exercise.Name, exercise.Type })
            .ToListAsync(cancellationToken);

        if (found.Count != exerciseIds.Count)
        {
            throw new MesocycleGenerationException("Šablon sadrži vežbu koja ne postoji.");
        }

        var typeById = found.ToDictionary(exercise => exercise.Id);
        foreach (var exercise in request.Days.SelectMany(day => day.Exercises))
        {
            RequireUnitOfType(exercise, typeById[exercise.ExerciseId].Name, typeById[exercise.ExerciseId].Type);
        }

        var overTheCap = request.Days
            .SelectMany(day => day.Exercises)
            .FirstOrDefault(exercise =>
                typeById[exercise.ExerciseId].Type != ExerciseType.Timed
                && exercise.RepRangeMax > GoalPrescriptions.MaxTemplateReps(typeById[exercise.ExerciseId].Type));

        if (overTheCap is not null)
        {
            var exercise = typeById[overTheCap.ExerciseId];
            throw new MesocycleGenerationException(
                $"{exercise.Name} je složena vežba i ide najviše do {GoalPrescriptions.MaxTemplateReps(exercise.Type)} "
                + "ponavljanja: iznad toga se iz serije ne može proceniti maksimum. "
                + $"Do {TrainingConstants.IsolationMaxReps} smeju samo izolacije.");
        }

        return name;
    }

    /// <summary>
    /// Vežba na vreme nosi trajanje, a svaka druga ponavljanja. Pogrešna jedinica se odbija, a ne zamenjuje
    /// podrazumevanom: korisnik bi dobio plan sa brojem koji nije uneo.
    /// </summary>
    private static void RequireUnitOfType(SaveCustomTemplateExerciseDto exercise, string name, ExerciseType type)
    {
        if (type == ExerciseType.Timed)
        {
            if (exercise.SecondsMin is null || exercise.SecondsMax is null
                || exercise.RepRangeMin != 0 || exercise.RepRangeMax != 0)
            {
                throw new MesocycleGenerationException($"{name} se radi na vreme: unesi trajanje serije u sekundama.");
            }

            return;
        }

        if (exercise.SecondsMin is not null || exercise.SecondsMax is not null
            || exercise.RepRangeMin < Periodization.MinReps)
        {
            throw new MesocycleGenerationException(
                $"{name} se radi u ponavljanjima: unesi opseg od najmanje {Periodization.MinReps}.");
        }
    }

    private static void FillDays(UserWorkoutTemplate template, SaveCustomTemplateRequest request)
    {
        for (var dayIndex = 0; dayIndex < request.Days.Count; dayIndex++)
        {
            var requestDay = request.Days[dayIndex];
            var day = new UserWorkoutTemplateDay
            {
                Id = Guid.NewGuid(),
                Name = requestDay.Name.Trim(),
                Order = dayIndex + 1
            };

            for (var exerciseIndex = 0; exerciseIndex < requestDay.Exercises.Count; exerciseIndex++)
            {
                var requestExercise = requestDay.Exercises[exerciseIndex];
                day.Exercises.Add(new UserWorkoutTemplateExercise
                {
                    Id = Guid.NewGuid(),
                    ExerciseId = requestExercise.ExerciseId,
                    Order = exerciseIndex + 1,
                    Sets = requestExercise.Sets,
                    RepRangeMin = requestExercise.RepRangeMin,
                    RepRangeMax = requestExercise.RepRangeMax,
                    SecondsMin = requestExercise.SecondsMin,
                    SecondsMax = requestExercise.SecondsMax
                });
            }

            template.Days.Add(day);
        }
    }

    private static CustomTemplateDto ToDto(UserWorkoutTemplate template)
    {
        return new CustomTemplateDto
        {
            Id = template.Id,
            Key = CustomTemplateKey.For(template.Id),
            Name = template.Name,
            Days = template.Days
                .OrderBy(day => day.Order)
                .Select(day => new CustomTemplateDayDto
                {
                    Name = day.Name,
                    Exercises = day.Exercises
                        .OrderBy(exercise => exercise.Order)
                        .Select(exercise => new CustomTemplateExerciseDto
                        {
                            ExerciseId = exercise.ExerciseId,
                            ExerciseName = exercise.Exercise.Name,
                            Sets = exercise.Sets,
                            RepRangeMin = exercise.RepRangeMin,
                            RepRangeMax = exercise.RepRangeMax,
                            SecondsMin = exercise.SecondsMin,
                            SecondsMax = exercise.SecondsMax
                        })
                        .ToList()
                })
                .ToList()
        };
    }
}
