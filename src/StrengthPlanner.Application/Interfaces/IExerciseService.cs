using StrengthPlanner.Application.DTOs.Exercises;

namespace StrengthPlanner.Application.Interfaces;

public interface IExerciseService
{
    /// <summary>
    /// Sve vežbe vidljive korisniku: sistemske + njegove custom vežbe
    /// (tuđe custom vežbe se ne vraćaju).
    /// </summary>
    Task<IReadOnlyList<ExerciseDto>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Kreira korisničku (custom) vežbu sa doprinosima mišićnim grupama.</summary>
    Task<ExerciseDto> CreateCustomAsync(Guid userId, CreateExerciseRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Menja sopstvenu vežbu. Naziv, oprema i mišići se menjaju uvek; tip, i prelazak na opremu Bodyweight ili sa
    /// nje, samo dok vežba nije ni u jednom planu ili šablonu.
    /// </summary>
    Task<ExerciseDto> UpdateCustomAsync(
        Guid userId,
        Guid exerciseId,
        CreateExerciseRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Sklanja sopstvenu vežbu iz ponude, ili je vraća. Istorija, planovi i šabloni se ne menjaju.</summary>
    Task<ExerciseDto> SetArchivedAsync(
        Guid userId,
        Guid exerciseId,
        bool archived,
        CancellationToken cancellationToken = default);

    /// <summary>Nazivi svih mišićnih grupa (za formu dodavanja vežbe).</summary>
    Task<IReadOnlyList<string>> GetMuscleGroupNamesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Postavlja korisnički korak opterećenja za vežbu; null briše override i vraća
    /// podrazumevani korak izveden iz sprave.
    /// </summary>
    Task<ExerciseDto> SetWeightStepAsync(
        Guid userId,
        Guid exerciseId,
        decimal? weightStepKg,
        CancellationToken cancellationToken = default);
}
