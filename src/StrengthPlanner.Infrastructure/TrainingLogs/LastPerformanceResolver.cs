using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.TrainingLogs;

/// <summary>
/// The last time each exercise was done: its sets in the most recent completed workout other than the
/// one being read. "Most recent" is by when the sets were lifted, not by the plan's dates, because a
/// workout can be done on another day than the plan gave it.
///
/// Two rules from review of #182, both the ones progression follows for today's load:
/// <list type="bullet">
/// <item>A deload week is not "last time": its load and effort were lowered on purpose, and progression
/// resumes from the last training week (<c>SessionOutcomes.LoadResumePointsAsync</c>).</item>
/// <item>The same day of the same block comes first: today's load was computed from this day's previous
/// session in the block, and an exercise on two days of the week is done differently on each. Only
/// inside the block, because day names repeat across templates ("Day A" is in three), and a "Day A"
/// from a block months ago is not the session today's load came from (check of #182). Otherwise the
/// most recent lift wins.</item>
/// </list>
///
/// A plan in seconds is shown only sets in seconds, and one in repetitions only sets in repetitions: an
/// exercise that became one done for time has both, and "12 reps" is no answer to how long it was held.
/// </summary>
public static class LastPerformanceResolver
{
    /// <param name="heldExerciseIds">Those of <paramref name="exerciseIds"/> the workout plans in seconds.</param>
    /// <summary>Exercise id to the sets of its last performance, in set order; an exercise never done is absent.</summary>
    public static async Task<IReadOnlyDictionary<Guid, IReadOnlyList<SetLog>>> ResolveAsync(
        AppDbContext db,
        Guid userId,
        Guid sessionId,
        Guid mesocycleId,
        string dayLabel,
        IReadOnlyCollection<Guid> exerciseIds,
        IReadOnlyCollection<Guid> heldExerciseIds,
        CancellationToken cancellationToken)
    {
        if (exerciseIds.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyList<SetLog>>();
        }

        var performances = await db.SetLogs
            .AsNoTracking()
            .Where(set => exerciseIds.Contains(set.ExercisePlan.ExerciseId)
                          && heldExerciseIds.Contains(set.ExercisePlan.ExerciseId) == (set.Seconds != null)
                          && set.ExercisePlan.WorkoutSessionId != sessionId
                          && set.ExercisePlan.WorkoutSession.Status == SessionStatus.Completed
                          && !set.ExercisePlan.WorkoutSession.TrainingWeek.IsDeload
                          && set.ExercisePlan.WorkoutSession.TrainingWeek.Mesocycle.UserId == userId)
            .GroupBy(set => new
            {
                set.ExercisePlan.ExerciseId,
                set.ExercisePlanId,
                set.ExercisePlan.WorkoutSession.DayLabel,
                set.ExercisePlan.WorkoutSession.TrainingWeek.MesocycleId,
            })
            .Select(group => new
            {
                group.Key.ExerciseId,
                group.Key.ExercisePlanId,
                group.Key.DayLabel,
                group.Key.MesocycleId,
                LiftedAt = group.Max(set => set.PerformedAt),
            })
            .ToListAsync(cancellationToken);

        var latestPlanByExercise = performances
            .GroupBy(performance => performance.ExerciseId)
            .ToDictionary(
                group => group.Key,
                group => group
                    .OrderByDescending(performance => performance.MesocycleId == mesocycleId && performance.DayLabel == dayLabel)
                    .ThenByDescending(performance => performance.LiftedAt)
                    .First().ExercisePlanId);

        if (latestPlanByExercise.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyList<SetLog>>();
        }

        var planIds = latestPlanByExercise.Values.ToList();
        var sets = await db.SetLogs
            .AsNoTracking()
            .Where(set => planIds.Contains(set.ExercisePlanId))
            .ToListAsync(cancellationToken);
        var setsByPlan = sets
            .GroupBy(set => set.ExercisePlanId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<SetLog>)group.OrderBy(set => set.SetNumber).ToList());

        return latestPlanByExercise
            .Where(pair => setsByPlan.ContainsKey(pair.Value))
            .ToDictionary(pair => pair.Key, pair => setsByPlan[pair.Value]);
    }
}
