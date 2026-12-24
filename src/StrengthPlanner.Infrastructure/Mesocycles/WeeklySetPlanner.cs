using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Analytics;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.Mesocycles;

/// <summary>
/// Keeps the set proposals of a block pointed at the optimal volume zone.
///
/// The same call does both halves of the feature, which is what keeps them consistent:
/// when a block is generated every week is balanced from scratch, and when a session is
/// completed the weeks that still have untouched sessions are balanced again — this time
/// against what the lifter has actually banked. Because the allocator always starts from
/// the prescription rather than from its own previous answer, running it repeatedly
/// converges instead of drifting.
///
/// Only sessions that are still <see cref="SessionStatus.Planned"/> <b>and</b> hold no
/// logged sets are open to change. A session someone has already started logging into is
/// a session in progress, whatever its stored status says, and its proposal must not move
/// under their hands. It also keeps the arithmetic honest: its sets are counted once, as
/// volume already performed, and never a second time as volume still planned.
///
/// Deload weeks are skipped entirely. Their halved sets are the whole point of the week,
/// and pulling them back up to the target would undo the rest.
///
/// What the week aims at comes from <see cref="WeeklyVolumeTargetResolver"/> rather than
/// straight from MAV. Aiming every week at MAV erased the one thing a periodization model
/// says out loud: measured on a linear hypertrophy block, the prescription for chest ran
/// 20, 20, 16, 16, 12 sets and every week came out of balancing at 16.
/// </summary>
public sealed class WeeklySetPlanner
{
    private readonly AppDbContext _db;
    private readonly VolumeLandmarkService _landmarks;
    private readonly WeeklyVolumeTargetResolver _weeklyTargets;

    public WeeklySetPlanner(
        AppDbContext db,
        VolumeLandmarkService landmarks,
        WeeklyVolumeTargetResolver weeklyTargets)
    {
        _db = db;
        _landmarks = landmarks;
        _weeklyTargets = weeklyTargets;
    }

    /// <summary>
    /// Rebalances every week of the block that still has an untouched session. Changes stay
    /// in the change tracker — the caller decides when they are written.
    /// </summary>
    public async Task<IReadOnlyList<SetAdjustment>> RebalanceAsync(
        Guid userId,
        Guid mesocycleId,
        CancellationToken cancellationToken)
    {
        var weeks = await _db.TrainingWeeks
            .AsNoTracking()
            .Where(week => week.MesocycleId == mesocycleId
                           && week.Mesocycle.UserId == userId
                           && !week.IsDeload
                           && week.Sessions.Any(session =>
                               session.Status == SessionStatus.Planned
                               && !session.ExercisePlans.Any(plan => plan.SetLogs.Any())))
            .OrderBy(week => week.WeekNumber)
            .Select(week => new { week.Id, week.WeekNumber })
            .ToListAsync(cancellationToken);

        if (weeks.Count == 0)
        {
            return [];
        }

        var landmarks = await _landmarks.GetEffectiveAsync(userId, mesocycleId, cancellationToken);
        var muscleNames = await _db.MuscleGroups
            .AsNoTracking()
            .ToDictionaryAsync(group => group.Id, group => group.Name, cancellationToken);
        var goal = await _db.Mesocycles
            .AsNoTracking()
            .Where(mesocycle => mesocycle.Id == mesocycleId && mesocycle.UserId == userId)
            .Select(mesocycle => mesocycle.Goal)
            .FirstAsync(cancellationToken);

        var adjustments = new List<SetAdjustment>();

        foreach (var week in weeks)
        {
            adjustments.AddRange(await RebalanceWeekAsync(
                userId,
                week.Id,
                week.WeekNumber,
                goal,
                landmarks,
                muscleNames,
                cancellationToken));
        }

        return adjustments;
    }

    private async Task<IReadOnlyList<SetAdjustment>> RebalanceWeekAsync(
        Guid userId,
        Guid trainingWeekId,
        int weekNumber,
        Goal goal,
        IReadOnlyDictionary<Guid, EffectiveLandmark> landmarks,
        IReadOnlyDictionary<Guid, string> muscleNames,
        CancellationToken cancellationToken)
    {
        // Praćeni upit namerno: pri generisanju bloka ovo vraća iste instance koje je
        // generator upravo napravio, pa balansiranje stigne i u odgovor koji korisnik
        // dobija, a ne tek u bazu.
        var plans = await _db.ExercisePlans
            .Include(plan => plan.WorkoutSession)
            .Include(plan => plan.Exercise)
            .Where(plan => plan.WorkoutSession.TrainingWeekId == trainingWeekId
                           && plan.WorkoutSession.TrainingWeek.Mesocycle.UserId == userId
                           && plan.WorkoutSession.Status == SessionStatus.Planned
                           && !plan.WorkoutSession.ExercisePlans.Any(other => other.SetLogs.Any()))
            .OrderBy(plan => plan.WorkoutSession.Date)
                .ThenBy(plan => plan.WorkoutSession.DayLabel)
                .ThenBy(plan => plan.Order)
            .ToListAsync(cancellationToken);

        if (plans.Count == 0)
        {
            return [];
        }

        var exerciseIds = plans.Select(plan => plan.ExerciseId).Distinct().ToList();
        var musclesByExerciseId = await LoadMuscleLoadsAsync(exerciseIds, cancellationToken);

        var slots = plans
            .Select(plan => new ExerciseSetSlot(
                plan.Id,
                plan.WorkoutSessionId,
                plan.PrescribedSets,
                musclesByExerciseId.GetValueOrDefault(plan.ExerciseId, []),
                // U bloku snage glavna dizanja nose propis bloka; volumen po mišiću se
                // podešava pomoćnim radom oko njih.
                IsMainLift: GoalPrescriptions.IsMainLift(goal, plan.Exercise.Type, plan.BaseRepRangeMax),
                MaxSets: plan.MaxSets))
            .ToList();

        // Šta je nedelja već upisala. Dve mere, jer na dva pitanja odgovaraju: koliko
        // stimulusa još nedostaje do cilja, i koliko je oporavka već potrošeno.
        var responses = await _landmarks.GetWeeklyResponsesAsync(userId, trainingWeekId, cancellationToken);
        var completedStimulative = responses.ToDictionary(
            entry => entry.Key,
            entry => entry.Value.PerformedSets);
        var completedRaw = responses.ToDictionary(
            entry => entry.Key,
            entry => entry.Value.RawSets);

        // Cilj nedelje, a ne MAV: faza volumena i faza intenziteta se razlikuju upravo po
        // kolicini rada, pa cilj mora da se pomera zajedno sa propisom. Ravna nedelja daje
        // odnos jedan, dakle tacno MAV - zatecen blok se ne menja.
        var weeklyTargets = await _weeklyTargets.ResolveAsync(
            userId,
            trainingWeekId,
            landmarks,
            cancellationToken);

        var targets = slots
            .SelectMany(slot => slot.Muscles.Select(muscle => muscle.MuscleGroupId))
            .Concat(responses.Keys)
            .Distinct()
            .Where(weeklyTargets.ByMuscleGroupId.ContainsKey)
            .OrderBy(muscleGroupId => muscleGroupId)
            .Select(muscleGroupId => weeklyTargets.ByMuscleGroupId[muscleGroupId])
            .ToList();

        var allocated = WeeklySetAllocation.Allocate(slots, targets, completedStimulative, completedRaw);

        // Zašto se koja vežba pomerila čita se iz konačne raspodele (SetChangeExplanation):
        // polazno stanje tu ne služi, jer pritisak koji je vežbu pomerio u njemu često još
        // ne postoji. Granica po treningu se pita uzročno - da li bi bez nje vežba ostala
        // viša - pa se ista raspodela računa i bez granice.
        var withoutCeiling = WeeklySetAllocation.AllocateWithoutSessionCeiling(
            slots, targets, completedStimulative, completedRaw);
        var balancedWeek = new BalancedWeek(
            WeeklySetAllocation.Project(slots, allocated, completedStimulative),
            WeeklySetAllocation.Project(slots, allocated, completedRaw),
            withoutCeiling,
            WeeklySetAllocation.ProjectPerSession(slots, withoutCeiling),
            targets.ToDictionary(target => target.MuscleGroupId),
            WeeklySetAllocation.ProjectPerSession(slots, allocated));
        var slotById = slots.ToDictionary(slot => slot.Id);

        var adjustments = new List<SetAdjustment>();

        foreach (var plan in plans)
        {
            if (!allocated.TryGetValue(plan.Id, out var sets) || sets == plan.TargetSets)
            {
                continue;
            }

            var previousSets = plan.TargetSets;
            plan.TargetSets = sets;

            var cause = SetChangeExplanation.Explain(slotById[plan.Id], previousSets, sets, balancedWeek);

            adjustments.Add(new SetAdjustment(
                plan.WorkoutSessionId,
                weekNumber,
                plan.WorkoutSession.DayLabel,
                plan.ExerciseId,
                plan.Exercise.Name,
                previousSets,
                sets,
                cause is null ? null : muscleNames.GetValueOrDefault(cause.MuscleGroupId),
                cause?.Reason));
        }

        return adjustments;
    }

    private async Task<Dictionary<Guid, IReadOnlyList<MuscleLoad>>> LoadMuscleLoadsAsync(
        IReadOnlyList<Guid> exerciseIds,
        CancellationToken cancellationToken)
    {
        var muscles = await _db.ExerciseMuscles
            .AsNoTracking()
            .Where(muscle => exerciseIds.Contains(muscle.ExerciseId))
            .Select(muscle => new
            {
                muscle.ExerciseId,
                muscle.MuscleGroupId,
                muscle.Contribution
            })
            .ToListAsync(cancellationToken);

        return muscles
            .GroupBy(muscle => muscle.ExerciseId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<MuscleLoad>)group
                    .Select(muscle => new MuscleLoad(muscle.MuscleGroupId, muscle.Contribution))
                    .ToList());
    }
}

/// <summary>
/// One set proposal the volume balancing moved, for the message shown after a workout.
/// </summary>
/// <param name="SessionId">Session whose proposal changed.</param>
/// <param name="WeekNumber">Week that session belongs to.</param>
/// <param name="DayLabel">Day label of that session, e.g. "Push".</param>
/// <param name="ExerciseId">Exercise whose proposal changed.</param>
/// <param name="ExerciseName">Name of that exercise.</param>
/// <param name="FromSets">Sets proposed before this rebalance — what the lifter last saw.</param>
/// <param name="ToSets">Sets proposed now.</param>
/// <param name="Muscle">Muscle group whose volume best explains the change.</param>
/// <param name="Reason">Whether the week's target or one session's ceiling asked for it.</param>
public sealed record SetAdjustment(
    Guid SessionId,
    int WeekNumber,
    string DayLabel,
    Guid ExerciseId,
    string ExerciseName,
    int FromSets,
    int ToSets,
    string? Muscle,
    SetChangeReason? Reason);
