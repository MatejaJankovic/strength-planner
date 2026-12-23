using StrengthPlanner.Application.DTOs.Sessions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Infrastructure.Mesocycles;

namespace StrengthPlanner.Infrastructure.TrainingLogs;

/// <summary>
/// The answer to finishing a workout, and to saving a correction of one: both report the same
/// things, so both are built here.
/// </summary>
public static class CompletionResults
{
    public static CompleteSessionResultDto Build(
        WorkoutSession session,
        SessionOutcome outcome,
        WorkoutComparison totals,
        DeloadOutcome? autoDeload,
        IReadOnlyList<SetAdjustment> volumeAdjustments,
        MacrocycleAdvance? nextBlock)
    {
        return new CompleteSessionResultDto
        {
            SessionId = session.Id,
            Status = session.Status.ToString(),
            Exercises = outcome.Summaries,
            // Ispravka sme da obriše i poslednju seriju: tada nema šta da se sabere ni poredi.
            Totals = totals.Current.SetCount > 0 ? ToDto(totals.Current, session.TrainingWeek.WeekNumber) : null,
            PreviousTotals = totals is { Current.SetCount: > 0, Previous: { } previous, PreviousWeek: { } previousWeek }
                ? ToDto(previous, previousWeek)
                : null,
            NextDeloadWeek = outcome.NextDeloadWeek,
            // Prijavljuje se samo tekuća nedelja. Balansiranje dodiruje i one koje tek
            // dolaze (granice volumena su se možda pomerile ovim treningom), ali posledica
            // OVOG treninga koju korisnik može da vidi na svom planu je ono što mu preostaje
            // u ovoj nedelji.
            VolumeAdjustments = volumeAdjustments
                .Where(adjustment => adjustment.WeekNumber == session.TrainingWeek.WeekNumber)
                .Select(adjustment => new SetAdjustmentDto
                {
                    SessionId = adjustment.SessionId,
                    DayLabel = adjustment.DayLabel,
                    ExerciseName = adjustment.ExerciseName,
                    FromSets = adjustment.FromSets,
                    ToSets = adjustment.ToSets,
                    Muscle = adjustment.Muscle,
                    Reason = adjustment.Reason?.ToString()
                })
                .ToList(),
            AutoDeload = ToDto(autoDeload),
            NextBlock = ToDto(nextBlock)
        };
    }

    /// <summary>
    /// A workout finished without a single set, settled as skipped (G3). It has no exercises to report,
    /// but it may still have closed the week (a fatigue deload) or the block (the next one), and the
    /// lifter is told so the same way.
    /// </summary>
    public static CompleteSessionResultDto Skipped(Guid sessionId, DeloadOutcome? autoDeload, MacrocycleAdvance? nextBlock)
    {
        return new CompleteSessionResultDto
        {
            SessionId = sessionId,
            Status = Domain.Enums.SessionStatus.Skipped.ToString(),
            AutoDeload = ToDto(autoDeload),
            NextBlock = ToDto(nextBlock)
        };
    }

    private static WorkoutTotalsDto ToDto(WorkoutTotals totals, int weekNumber)
    {
        return new WorkoutTotalsDto
        {
            WeekNumber = weekNumber,
            SetCount = totals.SetCount,
            TonnageKg = totals.TonnageKg,
            DurationMinutes = totals.DurationMinutes
        };
    }

    private static AutoDeloadDto? ToDto(DeloadOutcome? autoDeload)
    {
        return autoDeload is null
            ? null
            : new AutoDeloadDto
            {
                TriggeredByWeek = autoDeload.TriggeredByWeek,
                DeloadWeek = autoDeload.DeloadWeek,
                FatigueScore = autoDeload.FatigueScore,
                PlannedDeloadReleasedWeek = autoDeload.PlannedDeloadReleasedWeek
            };
    }

    private static MacrocycleAdvanceDto? ToDto(MacrocycleAdvance? nextBlock)
    {
        return nextBlock is null
            ? null
            : new MacrocycleAdvanceDto
            {
                PlanName = nextBlock.PlanName,
                BlockOrder = nextBlock.BlockOrder,
                BlockCount = nextBlock.BlockCount,
                Goal = nextBlock.Goal.ToString(),
                MesocycleId = nextBlock.MesocycleId,
                MesocycleName = nextBlock.MesocycleName
            };
    }
}
