using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.TrainingLogs;

/// <summary>The totals of a finished workout next to those of the last comparable one.</summary>
/// <param name="Current">Totals of the finished workout.</param>
/// <param name="Previous">Totals of the workout it is compared with, or null when there is none.</param>
/// <param name="PreviousWeek">Week of the block that workout was in.</param>
public sealed record WorkoutComparison(WorkoutTotals Current, WorkoutTotals? Previous, int? PreviousWeek)
{
    /// <summary>
    /// Compares with the latest completed workout of the same day in an earlier week of the same block. Another day has other
    /// exercises and another block another prescription, so neither says anything about this one. A deload is
    /// left out on both sides: it is lighter on purpose, and a comparison would read as a loss or as a gain.
    /// </summary>
    public static async Task<WorkoutComparison> LoadAsync(
        AppDbContext db,
        Guid userId,
        WorkoutSession session,
        CancellationToken cancellationToken)
    {
        var current = WorkoutTotals.Of(session.ExercisePlans.SelectMany(plan => plan.SetLogs).Select(ToTimedSet).ToList());

        if (session.TrainingWeek.IsDeload)
        {
            return new WorkoutComparison(current, null, null);
        }

        var previous = await db.WorkoutSessions
            .AsNoTracking()
            .Where(candidate => candidate.TrainingWeek.MesocycleId == session.TrainingWeek.MesocycleId
                                && candidate.TrainingWeek.Mesocycle.UserId == userId
                                && candidate.DayLabel == session.DayLabel
                                && candidate.Status == SessionStatus.Completed
                                && !candidate.TrainingWeek.IsDeload
                                && candidate.TrainingWeek.WeekNumber < session.TrainingWeek.WeekNumber
                                && candidate.ExercisePlans.Any(plan => plan.SetLogs.Any()))
            .OrderByDescending(candidate => candidate.TrainingWeek.WeekNumber)
            .Select(candidate => new { candidate.Id, candidate.TrainingWeek.WeekNumber })
            .FirstOrDefaultAsync(cancellationToken);

        if (previous is null)
        {
            return new WorkoutComparison(current, null, null);
        }

        // Sabira se u memoriji: SQLite u probnom sklopu ne ume da množi decimalu u upitu.
        var sets = await db.SetLogs
            .AsNoTracking()
            .Where(set => set.ExercisePlan.WorkoutSessionId == previous.Id
                          && set.ExercisePlan.WorkoutSession.TrainingWeek.Mesocycle.UserId == userId)
            .ToListAsync(cancellationToken);

        return new WorkoutComparison(current, WorkoutTotals.Of(sets.Select(ToTimedSet).ToList()), previous.WeekNumber);
    }

    private static TimedSet ToTimedSet(SetLog set)
    {
        return new TimedSet(set.WeightKg + set.BodyweightLoadKg, set.Reps, set.PerformedAt);
    }
}
