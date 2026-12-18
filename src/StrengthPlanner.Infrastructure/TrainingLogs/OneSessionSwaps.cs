using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.TrainingLogs;

/// <summary>
/// Zamena vežbe samo za jedan trening postoji samo u treningu koji je počeo (ExerciseSubstitutionService).
/// Kad se trening vrati na plan (otkazan početak) ili zabeleži kao preskočen (završen bez serije), zamena se
/// poništava: planiran trening prepisuju progresija, deload i nov maksimum, a preskočen nov maksimum, svi po
/// vežbi plana, pa bi zamena u njemu zadržala zastarelu težinu vežbe bloka (pregled #185). Zamena samo za
/// jedan trening tako postoji samo u treningu u toku i u odrađenom.
/// </summary>
internal static class OneSessionSwaps
{
    /// <summary>
    /// Vraća vežbu bloka, sa težinom koju je imala pre zamene, na svako mesto treninga koje je zamenjeno
    /// samo za njega i nema upisanu seriju. Vraća koliko je mesta vraćeno.
    /// </summary>
    public static Task<int> UndoAsync(AppDbContext db, Guid sessionId, CancellationToken cancellationToken)
    {
        return db.ExercisePlans
            .Where(plan => plan.WorkoutSessionId == sessionId
                           && plan.ReplacedExerciseId != null
                           && !plan.SetLogs.Any())
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(plan => plan.ExerciseId, plan => plan.ReplacedExerciseId!.Value)
                    .SetProperty(plan => plan.TargetWeightKg, plan => plan.ReplacedTargetWeightKg)
                    .SetProperty(plan => plan.ReplacedExerciseId, (Guid?)null)
                    .SetProperty(plan => plan.ReplacedTargetWeightKg, (decimal?)null),
                cancellationToken);
    }
}
