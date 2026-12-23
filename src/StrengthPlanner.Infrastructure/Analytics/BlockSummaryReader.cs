using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.DTOs.Analytics;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.Analytics;

/// <summary>
/// Reads what one block brought: workouts done, tonnage, the change of the estimated maximum per exercise and the
/// records (test report: after 16 of 16 workouts only a list of finished weeks was left).
///
/// Estimates are read from the sets and not from the stored records: workouts finished before estimates were
/// tied to a workout have no link to one, and a deload writes none. The rule is the same one completion uses
/// (<see cref="E1RmCalculator.BestEstimate"/>).
/// </summary>
internal static class BlockSummaryReader
{
    public static async Task<BlockSummaryDto> ReadAsync(
        AppDbContext db,
        Guid userId,
        Guid mesocycleId,
        CancellationToken cancellationToken)
    {
        var block = await db.Mesocycles
            .AsNoTracking()
            .Where(mesocycle => mesocycle.Id == mesocycleId && mesocycle.UserId == userId)
            .Select(mesocycle => new { mesocycle.Id, mesocycle.Name })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new TrainingLogException(TrainingLogErrorType.NotFound, "Mesocycle was not found.");

        var statuses = await db.WorkoutSessions
            .AsNoTracking()
            .Where(session => session.TrainingWeek.MesocycleId == mesocycleId
                              && session.TrainingWeek.Mesocycle.UserId == userId)
            .Select(session => session.Status)
            .ToListAsync(cancellationToken);

        var hasNextBlock = await db.MacrocycleBlocks
            .AsNoTracking()
            .Where(current => current.MesocycleId == mesocycleId && current.Macrocycle.UserId == userId)
            .AnyAsync(
                current => current.Macrocycle.Blocks.Any(other => other.Order > current.Order),
                cancellationToken);

        var sets = await db.SetLogs
            .AsNoTracking()
            .Where(set => set.ExercisePlan.WorkoutSession.TrainingWeek.MesocycleId == mesocycleId
                          && set.ExercisePlan.WorkoutSession.TrainingWeek.Mesocycle.UserId == userId
                          && set.ExercisePlan.WorkoutSession.Status == SessionStatus.Completed)
            .Select(set => new BlockSet(
                set.ExercisePlan.ExerciseId,
                set.ExercisePlan.Exercise.Name,
                set.ExercisePlan.WorkoutSession.TrainingWeek.WeekNumber,
                set.ExercisePlan.WorkoutSession.TrainingWeek.IsDeload,
                set.PerformedAt,
                new LoggedSet(set.WeightKg, set.Reps, set.Rir, set.IsFailure, set.BodyweightLoadKg)))
            .ToListAsync(cancellationToken);

        var summary = new BlockSummaryDto
        {
            MesocycleId = block.Id,
            Name = block.Name,
            IsFinished = statuses.Count > 0
                         && statuses.All(status => status is SessionStatus.Completed or SessionStatus.Skipped),
            HasNextBlock = hasNextBlock,
            CompletedSessions = statuses.Count(status => status == SessionStatus.Completed),
            SkippedSessions = statuses.Count(status => status == SessionStatus.Skipped),
            TotalSessions = statuses.Count,
            SetCount = sets.Count,
            TonnageKg = sets.Sum(set => set.Log.TotalLoadKg * set.Log.Reps)
        };

        if (sets.Count == 0)
        {
            return summary;
        }

        var calculator = new E1RmCalculator();
        var estimatesByExercise = sets
            .Where(set => !set.IsDeload)
            .GroupBy(set => new { set.ExerciseId, set.Exercise })
            .Select(group => new
            {
                group.Key.ExerciseId,
                group.Key.Exercise,
                IsBodyweight = group.Any(set => set.Log.BodyweightLoadKg > 0),
                Weeks = group
                    .GroupBy(set => set.WeekNumber)
                    .Select(week => (Week: week.Key, Best: calculator.BestEstimate(week.Select(set => set.Log))))
                    .Where(week => week.Best is not null)
                    .Select(week => new WeeklyEstimate(week.Week, PersonalRecord.AsStored(week.Best!.Value)))
                    .ToList()
            })
            .Where(exercise => exercise.Weeks.Count > 0)
            .ToList();

        summary.Exercises = estimatesByExercise
            .Select(exercise => (Exercise: exercise, Progress: BlockProgress.Between(exercise.Weeks)))
            .Where(row => row.Progress is not null)
            .Select(row => new BlockExerciseProgressDto
            {
                ExerciseId = row.Exercise.ExerciseId,
                Exercise = row.Exercise.Exercise,
                IsBodyweight = row.Exercise.IsBodyweight,
                FirstWeek = row.Progress!.FirstWeek,
                FirstKg = row.Progress.FirstKg,
                LastWeek = row.Progress.LastWeek,
                LastKg = row.Progress.LastKg,
                ChangePercent = row.Progress.ChangePercent
            })
            .OrderByDescending(exercise => exercise.ChangePercent)
            .ThenBy(exercise => exercise.Exercise)
            .ToList();

        var firstSetAt = sets.Min(set => set.PerformedAt);
        var lastSetAt = sets.Max(set => set.PerformedAt);
        var exerciseIds = estimatesByExercise.Select(exercise => exercise.ExerciseId).ToList();

        // Šta je vežba imala pre bloka, i maksimum koji je vežbač upisao rukom dok je blok trajao: rekord ispod
        // broja koji je sam rekao ne bi bio rekord ni u rezimeu treninga. Procene iz samog bloka se ne čitaju,
        // jer su to iste serije.
        var earlier = (await db.OneRepMaxRecords
                .AsNoTracking()
                .Where(record => record.UserId == userId
                                 && exerciseIds.Contains(record.ExerciseId)
                                 && (record.RecordedAt < firstSetAt
                                     || (record.Source == OneRepMaxSource.Manual && record.RecordedAt <= lastSetAt)))
                .Select(record => new { record.ExerciseId, record.ValueKg })
                .ToListAsync(cancellationToken))
            .GroupBy(record => record.ExerciseId)
            .ToDictionary(group => group.Key, group => group.Max(record => record.ValueKg));

        summary.Records = estimatesByExercise
            .Select(exercise => new
            {
                exercise.ExerciseId,
                exercise.Exercise,
                Best = exercise.Weeks.Max(week => week.EstimateKg),
                Previous = earlier.TryGetValue(exercise.ExerciseId, out var value) ? value : (decimal?)null
            })
            .Where(exercise => PersonalRecord.IsNew(exercise.Best, exercise.Previous))
            .OrderBy(exercise => exercise.Exercise)
            .Select(exercise => new BlockRecordDto
            {
                ExerciseId = exercise.ExerciseId,
                Exercise = exercise.Exercise,
                ValueKg = exercise.Best,
                PreviousKg = exercise.Previous!.Value
            })
            .ToList();

        return summary;
    }

    private sealed record BlockSet(
        Guid ExerciseId,
        string Exercise,
        int WeekNumber,
        bool IsDeload,
        DateTime PerformedAt,
        LoggedSet Log);
}
