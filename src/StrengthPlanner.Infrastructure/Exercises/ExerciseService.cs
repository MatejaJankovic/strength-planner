using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.DTOs.Exercises;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Mesocycles;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.Exercises;

public class ExerciseService : IExerciseService
{
    private const decimal PrimaryContribution = 1.0m;
    private const decimal SecondaryContribution = 0.5m;

    private readonly AppDbContext _db;
    private readonly WeeklySetPlanner _setPlanner;

    public ExerciseService(AppDbContext db, WeeklySetPlanner setPlanner)
    {
        _db = db;
        _setPlanner = setPlanner;
    }

    public async Task<IReadOnlyList<ExerciseDto>> GetAllAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var exercises = await _db.Exercises
            .AsNoTracking()
            .Where(e => !e.IsCustom || e.CreatedByUserId == userId)
            .OrderBy(e => e.Name)
            .Select(e => new
            {
                e.Id,
                e.Name,
                e.Type,
                e.Equipment,
                e.IsCustom,
                e.IsArchived,
                e.WeightStepKg,
                e.BodyweightShare,
                Muscles = e.Muscles
                    .OrderByDescending(m => m.Contribution)
                    .Select(m => new MuscleContributionDto
                    {
                        MuscleGroup = m.MuscleGroup.Name,
                        Contribution = m.Contribution
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        var overrideByExerciseId = await WeightStepResolver.LoadOverridesAsync(_db, userId, cancellationToken);
        var ownIds = exercises.Where(exercise => exercise.IsCustom).Select(exercise => exercise.Id).ToList();
        var inUse = ownIds.Count == 0 ? [] : await InUseAsync(userId, ownIds, cancellationToken);

        return exercises
            .Select(exercise => new ExerciseDto
            {
                Id = exercise.Id,
                Name = exercise.Name,
                Type = exercise.Type.ToString(),
                Equipment = exercise.Equipment,
                IsCustom = exercise.IsCustom,
                IsArchived = exercise.IsArchived,
                IsInUse = inUse.Contains(exercise.Id),
                WeightStepKg = overrideByExerciseId.TryGetValue(exercise.Id, out var stepOverride)
                    ? stepOverride
                    : exercise.WeightStepKg,
                DefaultWeightStepKg = exercise.WeightStepKg,
                IsWeightStepOverridden = overrideByExerciseId.ContainsKey(exercise.Id),
                IsBodyweight = exercise.BodyweightShare > 0,
                Muscles = exercise.Muscles
            })
            .ToList();
    }

    public async Task<ExerciseDto> SetWeightStepAsync(
        Guid userId,
        Guid exerciseId,
        decimal? weightStepKg,
        CancellationToken cancellationToken = default)
    {
        var exercise = await _db.Exercises
            .AsNoTracking()
            .Include(e => e.Muscles)
                .ThenInclude(m => m.MuscleGroup)
            .FirstOrDefaultAsync(
                e => e.Id == exerciseId && (!e.IsCustom || e.CreatedByUserId == userId),
                cancellationToken);

        if (exercise is null)
        {
            throw new TrainingLogException(TrainingLogErrorType.NotFound, "Exercise was not found.");
        }

        // Kolona čuva dve decimale; zaokruži pre provere i upisa da odgovor ne bi
        // vraćao vrednost koju baza nikada neće pročitati nazad.
        var normalizedStepKg = weightStepKg.HasValue
            ? EquipmentWeightStep.Normalize(weightStepKg.Value)
            : (decimal?)null;

        if (normalizedStepKg.HasValue && !EquipmentWeightStep.IsValidStep(normalizedStepKg.Value))
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Validation,
                $"Weight step must be between {EquipmentWeightStep.MinStepKg} and {EquipmentWeightStep.MaxStepKg} kg.");
        }

        var setting = await _db.UserExerciseSettings.FirstOrDefaultAsync(
            s => s.UserId == userId && s.ExerciseId == exerciseId,
            cancellationToken);

        // Null ili vrednost jednaka podrazumevanoj: override nema smisla da postoji.
        var isReset = !normalizedStepKg.HasValue || normalizedStepKg.Value == exercise.WeightStepKg;

        if (isReset)
        {
            if (setting is not null)
            {
                _db.UserExerciseSettings.Remove(setting);
            }
        }
        else if (setting is null)
        {
            _db.UserExerciseSettings.Add(new UserExerciseSetting
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                ExerciseId = exerciseId,
                WeightStepKg = normalizedStepKg!.Value
            });
        }
        else
        {
            setting.WeightStepKg = normalizedStepKg!.Value;
        }

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Jedinstveni indeks (UserId, ExerciseId): dva istovremena prva override-a.
            throw new TrainingLogException(
                TrainingLogErrorType.Conflict,
                "Weight step for this exercise was changed concurrently. Try again.");
        }

        return ToDto(
            exercise,
            isReset ? null : normalizedStepKg,
            exercise.IsCustom && (await InUseAsync(userId, [exercise.Id], cancellationToken)).Count > 0);
    }

    public async Task<ExerciseDto> CreateCustomAsync(
        Guid userId,
        CreateExerciseRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var content = await ReadContentAsync(userId, exerciseId: null, request, cancellationToken);
        var exercise = new Exercise
        {
            Id = Guid.NewGuid(),
            Name = content.Name,
            Type = content.Type,
            Equipment = content.Equipment,
            IsCustom = true,
            CreatedByUserId = userId,
            WeightStepKg = EquipmentWeightStep.ForEquipment(content.Equipment),
            Muscles = content.Muscles
                .Select(muscle => new ExerciseMuscle { MuscleGroup = muscle.Group, Contribution = muscle.Contribution })
                .ToList()
        };

        _db.Exercises.Add(exercise);
        await _db.SaveChangesAsync(cancellationToken);

        return ToDto(exercise, stepOverrideKg: null, isInUse: false);
    }

    public async Task<ExerciseDto> UpdateCustomAsync(
        Guid userId,
        Guid exerciseId,
        CreateExerciseRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Provera da vežba nije ni u planu ni u šablonu važi samo ako nijedan ne može da nastane između nje i upisa.
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await AccountTrainingLock.AcquireAsync(_db, userId, cancellationToken);

        var exercise = await LoadOwnAsync(userId, exerciseId, cancellationToken);
        var content = await ReadContentAsync(userId, exerciseId, request, cancellationToken);
        var isInUse = (await InUseAsync(userId, [exerciseId], cancellationToken)).Count > 0;

        // Tip bira opseg i gornju granicu ponavljanja, a oprema Bodyweight kaže da se vežba radi bez tereta. Planovi
        // i šabloni u kojima vežba jeste su propisani po starom odgovoru.
        if (isInUse
            && (content.Type != exercise.Type || IsUnloaded(content.Equipment) != IsUnloaded(exercise.Equipment)))
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Validation,
                "The type of an exercise that is already in a plan or a template cannot be changed, nor whether it is loaded.");
        }

        exercise.Name = content.Name;
        exercise.Type = content.Type;
        exercise.Equipment = content.Equipment;
        exercise.WeightStepKg = EquipmentWeightStep.ForEquipment(content.Equipment);
        var musclesChanged = ReplaceMuscles(exercise, content.Muscles);

        var stepOverrideKg = await DropRedundantStepAsync(userId, exercise, cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);
        if (musclesChanged)
        {
            await RebalanceActiveBlockAsync(userId, exerciseId, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return ToDto(exercise, stepOverrideKg, isInUse);
    }

    /// <summary>
    /// Drugi mišići menjaju nedelju kao i zamena vežbe, pa se serije u treninzima koji čekaju ponovo raspoređuju, osim
    /// kad ih vežbač vodi po svom šablonu. Bez toga bi promena stigla tek uz sledeći završen trening, u čijem bi
    /// rezimeu stajala kao njegova posledica. Vežba ne mora da čeka ni u jednom treningu: i njene odrađene serije se
    /// broje po novim mišićima, pa ostatku nedelje treba drugi broj.
    /// </summary>
    private async Task RebalanceActiveBlockAsync(Guid userId, Guid exerciseId, CancellationToken cancellationToken)
    {
        var blocks = await _db.Mesocycles
            .Where(block => block.UserId == userId
                            && block.IsActive
                            && block.SetAllocation == SetAllocation.TargetVolume
                            && block.Weeks.Any(week => week.Sessions.Any(session =>
                                session.ExercisePlans.Any(plan => plan.ExerciseId == exerciseId))))
            .Select(block => block.Id)
            .ToListAsync(cancellationToken);

        foreach (var blockId in blocks)
        {
            await _setPlanner.RebalanceAsync(userId, blockId, cancellationToken);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ExerciseDto> SetArchivedAsync(
        Guid userId,
        Guid exerciseId,
        bool archived,
        CancellationToken cancellationToken = default)
    {
        var exercise = await LoadOwnAsync(userId, exerciseId, cancellationToken);
        exercise.IsArchived = archived;
        await _db.SaveChangesAsync(cancellationToken);

        var stepOverrideKg = await _db.UserExerciseSettings
            .Where(setting => setting.UserId == userId && setting.ExerciseId == exerciseId)
            .Select(setting => (decimal?)setting.WeightStepKg)
            .FirstOrDefaultAsync(cancellationToken);

        return ToDto(
            exercise,
            stepOverrideKg,
            (await InUseAsync(userId, [exerciseId], cancellationToken)).Count > 0);
    }

    /// <summary>Samo sopstvena vežba: sistemska i tuđa odgovaraju isto, kao da ne postoje.</summary>
    private async Task<Exercise> LoadOwnAsync(Guid userId, Guid exerciseId, CancellationToken cancellationToken)
    {
        return await _db.Exercises
            .Include(exercise => exercise.Muscles)
                .ThenInclude(link => link.MuscleGroup)
            .FirstOrDefaultAsync(
                exercise => exercise.Id == exerciseId && exercise.IsCustom && exercise.CreatedByUserId == userId,
                cancellationToken)
            ?? throw new TrainingLogException(TrainingLogErrorType.NotFound, "Exercise was not found.");
    }

    /// <summary>Koje od vežbi stoje u nekom planu ili šablonu, i kao vežba koju je jednokratna zamena sklonila.</summary>
    private async Task<HashSet<Guid>> InUseAsync(
        Guid userId,
        IReadOnlyCollection<Guid> exerciseIds,
        CancellationToken cancellationToken)
    {
        var plans = _db.ExercisePlans
            .Where(plan => plan.WorkoutSession.TrainingWeek.Mesocycle.UserId == userId);
        var planned = await plans
            .Where(plan => exerciseIds.Contains(plan.ExerciseId))
            .Select(plan => plan.ExerciseId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var replaced = await plans
            .Where(plan => plan.ReplacedExerciseId != null && exerciseIds.Contains(plan.ReplacedExerciseId.Value))
            .Select(plan => plan.ReplacedExerciseId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);
        var templated = await _db.UserWorkoutTemplateExercises
            .Where(row => row.UserWorkoutTemplateDay.UserWorkoutTemplate.UserId == userId
                          && exerciseIds.Contains(row.ExerciseId))
            .Select(row => row.ExerciseId)
            .Distinct()
            .ToListAsync(cancellationToken);

        return [.. planned, .. replaced, .. templated];
    }

    private static bool IsUnloaded(string equipment) =>
        string.Equals(equipment, "Bodyweight", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Udeli se usklađuju red po red: veza ima složen ključ (vežba, mišić), pa brisanje i novi red istog ključa
    /// ne mogu u isti upis. Vraća da li se išta promenilo.
    /// </summary>
    private bool ReplaceMuscles(Exercise exercise, IReadOnlyList<MuscleShare> muscles)
    {
        var before = exercise.Muscles.Select(link => (link.MuscleGroupId, link.Contribution)).ToHashSet();

        foreach (var link in exercise.Muscles.ToList())
        {
            var kept = muscles.FirstOrDefault(muscle => muscle.Group.Id == link.MuscleGroupId);
            if (kept is null)
            {
                exercise.Muscles.Remove(link);
                _db.ExerciseMuscles.Remove(link);
            }
            else
            {
                link.Contribution = kept.Contribution;
            }
        }

        foreach (var added in muscles.Where(muscle =>
                     exercise.Muscles.All(link => link.MuscleGroupId != muscle.Group.Id)))
        {
            exercise.Muscles.Add(new ExerciseMuscle
            {
                ExerciseId = exercise.Id,
                MuscleGroupId = added.Group.Id,
                MuscleGroup = added.Group,
                Contribution = added.Contribution
            });
        }

        return !before.SetEquals(muscles.Select(muscle => (muscle.Group.Id, muscle.Contribution)));
    }

    /// <summary>Sopstveni korak koji je posle promene opreme jednak podrazumevanom više nema šta da kaže.</summary>
    private async Task<decimal?> DropRedundantStepAsync(
        Guid userId,
        Exercise exercise,
        CancellationToken cancellationToken)
    {
        var setting = await _db.UserExerciseSettings.FirstOrDefaultAsync(
            candidate => candidate.UserId == userId && candidate.ExerciseId == exercise.Id,
            cancellationToken);

        if (setting is not null && setting.WeightStepKg == exercise.WeightStepKg)
        {
            _db.UserExerciseSettings.Remove(setting);
            return null;
        }

        return setting?.WeightStepKg;
    }

    private static ExerciseDto ToDto(Exercise exercise, decimal? stepOverrideKg, bool isInUse)
    {
        return new ExerciseDto
        {
            Id = exercise.Id,
            Name = exercise.Name,
            Type = exercise.Type.ToString(),
            Equipment = exercise.Equipment,
            IsCustom = exercise.IsCustom,
            IsArchived = exercise.IsArchived,
            IsInUse = isInUse,
            WeightStepKg = stepOverrideKg ?? exercise.WeightStepKg,
            DefaultWeightStepKg = exercise.WeightStepKg,
            IsWeightStepOverridden = stepOverrideKg.HasValue,
            // Lična vežba ne nosi udeo telesne mase: udele nose samo vežbe iz kataloga, gde su procenjeni
            // jednom za sve korisnike.
            IsBodyweight = exercise.BodyweightShare > 0,
            Muscles = exercise.Muscles
                .OrderByDescending(link => link.Contribution)
                .Select(link => new MuscleContributionDto
                {
                    MuscleGroup = link.MuscleGroup.Name,
                    Contribution = link.Contribution
                })
                .ToList()
        };
    }

    private sealed record MuscleShare(MuscleGroup Group, decimal Contribution);

    private sealed record ExerciseContent(
        string Name,
        ExerciseType Type,
        string Equipment,
        IReadOnlyList<MuscleShare> Muscles);

    /// <summary>
    /// Proverava zahtev za novu ili izmenjenu vežbu. <paramref name="exerciseId"/> je vežba koja se menja: njen
    /// sopstveni naziv nije zauzet.
    /// </summary>
    private async Task<ExerciseContent> ReadContentAsync(
        Guid userId,
        Guid? exerciseId,
        CreateExerciseRequest request,
        CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (name.Length == 0)
        {
            throw new TrainingLogException(TrainingLogErrorType.Validation, "Exercise name is required.");
        }

        if (!Enum.TryParse<ExerciseType>(request.Type, ignoreCase: true, out var exerciseType)
            || !Enum.IsDefined(exerciseType))
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Validation,
                "Exercise type must be 'Compound', 'Isolation' or 'Timed'.");
        }

        if (request.Muscles.Count == 0)
        {
            throw new TrainingLogException(TrainingLogErrorType.Validation, "At least one muscle group is required.");
        }

        var muscleNames = request.Muscles.Select(m => m.MuscleGroup.Trim()).ToList();
        if (muscleNames.Distinct(StringComparer.OrdinalIgnoreCase).Count() != muscleNames.Count)
        {
            throw new TrainingLogException(TrainingLogErrorType.Validation, "Duplicate muscle groups are not allowed.");
        }

        if (request.Muscles.Any(m => m.Contribution != PrimaryContribution && m.Contribution != SecondaryContribution))
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Validation,
                "Contribution must be 1.0 (primary) or 0.5 (secondary).");
        }

        var nameTaken = await _db.Exercises.AnyAsync(
            e => e.Name.ToLower() == name.ToLower()
                 && e.Id != exerciseId
                 && (!e.IsCustom || e.CreatedByUserId == userId),
            cancellationToken);

        if (nameTaken)
        {
            throw new TrainingLogException(TrainingLogErrorType.Conflict, "An exercise with the same name already exists.");
        }

        var muscleGroups = await _db.MuscleGroups
            .Where(group => muscleNames.Contains(group.Name))
            .ToListAsync(cancellationToken);
        var muscleGroupByName = muscleGroups.ToDictionary(
            group => group.Name,
            StringComparer.OrdinalIgnoreCase);

        var missing = muscleNames
            .Where(muscleName => !muscleGroupByName.ContainsKey(muscleName))
            .ToList();
        if (missing.Count > 0)
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Validation,
                $"Unknown muscle groups: {string.Join(", ", missing)}.");
        }

        return new ExerciseContent(
            name,
            exerciseType,
            request.Equipment.Trim(),
            request.Muscles
                .Select(muscle => new MuscleShare(muscleGroupByName[muscle.MuscleGroup.Trim()], muscle.Contribution))
                .ToList());
    }

    public async Task<IReadOnlyList<string>> GetMuscleGroupNamesAsync(
        CancellationToken cancellationToken = default)
    {
        return await _db.MuscleGroups
            .AsNoTracking()
            .OrderBy(group => group.Name)
            .Select(group => group.Name)
            .ToListAsync(cancellationToken);
    }
}
