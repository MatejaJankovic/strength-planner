using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.DTOs.Templates;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Application.Templates;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.Templates;

/// <summary>
/// Priprema katalog šablona za prikaz.
///
/// Čarobnjak je do sada nudio pun spisak vežbi iz šablona, a generator je taj spisak
/// skraćivao po nivou iskustva — naprednom vežbaču je obećavao šest vežbi, a davao tri.
/// Ovde se ista funkcija (<see cref="SessionComposition.ForLevel{T}"/>) primenjuje na
/// prikaz, pa je ono što korisnik bira ono što i dobija.
///
/// Lični šabloni idu kroz isti spisak, ali <b>neskraćeni</b>: njih je korisnik sastavio
/// vežbu po vežbu, pa se prikazuju onako kako će i biti odrađeni.
/// </summary>
public class TemplateService : ITemplateService
{
    private readonly AppDbContext _db;
    private readonly IWorkoutTemplateResolver _templateResolver;

    public TemplateService(AppDbContext db, IWorkoutTemplateResolver templateResolver)
    {
        _db = db;
        _templateResolver = templateResolver;
    }

    public async Task<IReadOnlyList<WorkoutTemplateDto>> GetForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var experienceLevel = await LevelOfAsync(userId, cancellationToken);

        var builtIn = WorkoutTemplateCatalog
            .GetAll()
            .Select(template => new WorkoutTemplateDto
            {
                Key = template.Key,
                Name = template.Name,
                IsCustom = false,
                Note = template.Note,
                Days = DaysFor(template, experienceLevel, Goal.Hypertrophy),
                StrengthDays = DaysFor(template, experienceLevel, Goal.Strength)
            })
            .ToList();

        var custom = await _db.UserWorkoutTemplates
            .AsNoTracking()
            .Include(template => template.Days)
                .ThenInclude(day => day.Exercises)
                    .ThenInclude(exercise => exercise.Exercise)
            .Where(template => template.UserId == userId)
            .OrderBy(template => template.Name)
            .ToListAsync(cancellationToken);

        // Lični šabloni idu prvi: korisnik koji ih je napravio traži njih, a ne katalog.
        return custom
            .Select(template =>
            {
                var days = template.Days
                    .OrderBy(day => day.Order)
                    .Select(day => new WorkoutTemplateDayDto
                    {
                        Name = day.Name,
                        Exercises = day.Exercises
                            .OrderBy(exercise => exercise.Order)
                            .Select(exercise => exercise.Exercise.Name)
                            .ToList()
                    })
                    .ToList();

                return new WorkoutTemplateDto
                {
                    Key = CustomTemplateKey.For(template.Id),
                    Name = template.Name,
                    IsCustom = true,
                    Note = null,
                    Days = days,
                    StrengthDays = days
                };
            })
            .Concat(builtIn)
            .ToList();
    }

    /// <inheritdoc />
    public async Task<SaveCustomTemplateRequest?> CopyBuiltInAsync(
        Guid userId,
        string templateKey,
        Goal goal,
        CancellationToken cancellationToken = default)
    {
        if (WorkoutTemplateCatalog.GetByKey(templateKey) is null)
        {
            return null;
        }

        // Isti put kojim šablon čita generator, i isti račun propisa: kopija koja bi brojeve izvodila sama
        // bi se od njega vremenom razišla.
        var template = await _templateResolver.ResolveAsync(userId, templateKey, goal, cancellationToken);
        if (template is null)
        {
            return null;
        }

        var sets = ExperienceProgramming.StartingSetsPerExercise(await LevelOfAsync(userId, cancellationToken));

        return new SaveCustomTemplateRequest
        {
            Name = template.Name,
            Days = template.Days
                .Select(day => new SaveCustomTemplateDayDto
                {
                    Name = day.Name,
                    Exercises = day.Exercises
                        .Select(planned =>
                        {
                            if (planned.Exercise.Type == ExerciseType.Timed)
                            {
                                return new SaveCustomTemplateExerciseDto
                                {
                                    ExerciseId = planned.Exercise.Id,
                                    Sets = sets,
                                    SecondsMin = HoldRange.Default.SecondsMin,
                                    SecondsMax = HoldRange.Default.SecondsMax
                                };
                            }

                            var range = GoalPrescriptions.ForExercise(
                                goal,
                                planned.Exercise.Type,
                                planned.Exercise.SuitsLowReps);

                            return new SaveCustomTemplateExerciseDto
                            {
                                ExerciseId = planned.Exercise.Id,
                                Sets = sets,
                                RepRangeMin = range.RepRangeMin,
                                RepRangeMax = range.RepRangeMax
                            };
                        })
                        .ToList()
                })
                .ToList()
        };
    }

    private async Task<ExperienceLevel> LevelOfAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await _db.Profiles
            .AsNoTracking()
            .Where(profile => profile.UserId == userId)
            .Select(profile => (ExperienceLevel?)profile.ExperienceLevel)
            .FirstOrDefaultAsync(cancellationToken) ?? ExperienceLevel.Intermediate;
    }

    // Tip vežbe se čita iz kataloga, a ne iz baze: katalog je izvor iz kojeg se baza i puni,
    // tu ga proveravaju testovi, i nema tihog svrstavanja nepoznatog naziva u izolacije.
    private static List<WorkoutTemplateDayDto> DaysFor(
        WorkoutTemplate template,
        ExperienceLevel experienceLevel,
        Goal goal)
    {
        return template.Days
            .Select(day => new WorkoutTemplateDayDto
            {
                Name = day.Name,
                Exercises = SessionComposition.MainLiftsFirst(
                    SessionComposition.ForLevel(
                        day.Exercises,
                        ExerciseCatalog.IsCompound,
                        experienceLevel,
                        goal),
                    name => ExerciseCatalog.Find(name) is { } exercise
                            && GoalPrescriptions.IsStrengthLift(goal, exercise.Type, exercise.SuitsLowReps))
            })
            .ToList();
    }
}
