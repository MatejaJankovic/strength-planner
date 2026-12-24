using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.DTOs.Analytics;
using StrengthPlanner.Application.DTOs.Mesocycles;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.Analytics;

/// <summary>
/// Reads what one block brought: workouts done, tonnage, the change of strength per exercise and the
/// records (test report: after 16 of 16 workouts only a list of finished weeks was left).
///
/// Everything is read from the sets, with the rules the rest of the app uses: <see cref="StrengthChange"/> for what
/// may be compared and <see cref="E1RmCalculator.BestEstimate"/> for the record. Stored estimates are not enough:
/// workouts finished before estimates were tied to a workout have no link to theirs.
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

        var sessions = await db.WorkoutSessions
            .AsNoTracking()
            .Where(session => session.TrainingWeek.MesocycleId == mesocycleId
                              && session.TrainingWeek.Mesocycle.UserId == userId)
            .Select(session => new { session.Id, session.Status, session.CompletedAt })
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
                set.ExercisePlan.Exercise.Type == ExerciseType.Timed,
                new LoggedSet(set.WeightKg, set.Reps, set.Rir, set.IsFailure, set.BodyweightLoadKg)))
            .ToListAsync(cancellationToken);

        var summary = new BlockSummaryDto
        {
            MesocycleId = block.Id,
            Name = block.Name,
            IsFinished = sessions.Count > 0
                         && sessions.All(session => session.Status is SessionStatus.Completed or SessionStatus.Skipped),
            HasNextBlock = hasNextBlock,
            CompletedSessions = sessions.Count(session => session.Status == SessionStatus.Completed),
            SkippedSessions = sessions.Count(session => session.Status == SessionStatus.Skipped),
            TotalSessions = sessions.Count,
            SetCount = sets.Count,
            TonnageKg = sets.Sum(set => set.Log.TotalLoadKg * set.Log.Reps)
        };

        // Vežba na vreme ulazi u broj serija, a ne u promenu snage, rekorde ni u broj vežbi koje se ne porede.
        var training = sets.Where(set => !set.IsDeload && !set.IsTimed).ToList();

        var progress = training
            // Serije upisane pre nego što je telesna masa ušla u račun nose 0, pa se sa novijima ne porede: razlika
            // bi bila telo, a ne snaga.
            .GroupBy(set => new { set.ExerciseId, set.Exercise, CarriesBody = set.Log.BodyweightLoadKg > 0 })
            .Select(group => (group.Key.ExerciseId, group.Key.Exercise, Progress: ProgressOf(group.ToList())))
            .GroupBy(row => row.ExerciseId)
            .Select(rows => rows.OrderByDescending(row => row.Progress?.LastWeek - row.Progress?.FirstWeek ?? 0).First())
            .ToList();

        summary.NotComparable = progress.Count(row => row.Progress is null);
        summary.Exercises = progress
            .Where(row => row.Progress is not null)
            .Select(row => new BlockExerciseProgressDto
            {
                ExerciseId = row.ExerciseId,
                Exercise = row.Exercise,
                FirstWeek = row.Progress!.FirstWeek,
                First = SetOf(training, row.Progress.FirstWeek, row.Progress.Pair.Previous),
                LastWeek = row.Progress.LastWeek,
                Last = SetOf(training, row.Progress.LastWeek, row.Progress.Pair.Current),
                ChangePercent = row.Progress.ChangePercent
            })
            .OrderByDescending(exercise => exercise.ChangePercent)
            .ThenBy(exercise => exercise.Exercise)
            .ToList();

        summary.Records = await RecordsAsync(
            db,
            userId,
            training,
            sessions.Select(session => session.Id).ToHashSet(),
            sessions.All(session => session.Status != SessionStatus.Completed || session.CompletedAt is not null),
            cancellationToken);

        return summary;
    }

    private static BlockProgress? ProgressOf(IReadOnlyCollection<BlockSet> sets)
    {
        return BlockProgress.Widest(sets
            .GroupBy(set => set.WeekNumber)
            .Select(week => new WeekOfSets(week.Key, week.Select(SampleOf).ToList()))
            .ToList());
    }

    private static StrengthSample SampleOf(BlockSet set)
    {
        return new StrengthSample(set.ExerciseId, set.Log.Reps, set.Log.Rir, set.Log.TotalLoadKg);
    }

    /// <summary>The logged set behind a compared sample, so the screen can show what was lifted.</summary>
    private static LastSetDto SetOf(IEnumerable<BlockSet> sets, int weekNumber, StrengthSample sample)
    {
        var log = sets.First(set => set.WeekNumber == weekNumber && SampleOf(set) == sample).Log;

        return new LastSetDto
        {
            WeightKg = log.WeightKg,
            Reps = log.Reps,
            Seconds = null,
            Rir = log.Rir,
            IsFailure = log.IsFailure,
            BodyweightLoadKg = log.BodyweightLoadKg
        };
    }

    /// <summary>
    /// The best set of the block per exercise, when it beat every maximum on file up to that set: those from before
    /// the block, and those typed or tested while it ran. The block's own estimates are not among them, being
    /// these same sets. An exercise with nothing on file before its best set has a starting point and not a
    /// record (<see cref="PersonalRecord.IsNew"/>).
    /// </summary>
    /// <param name="estimatesAreLinked">
    /// Whether every completed workout of the block wrote its estimate with a link to it. In older blocks an
    /// estimate without a link may be the workout's own, so there it is not read as a test set.
    /// </param>
    private static async Task<List<BlockRecordDto>> RecordsAsync(
        AppDbContext db,
        Guid userId,
        IReadOnlyCollection<BlockSet> training,
        IReadOnlySet<Guid> sessionIds,
        bool estimatesAreLinked,
        CancellationToken cancellationToken)
    {
        if (training.Count == 0)
        {
            return [];
        }

        var calculator = new E1RmCalculator();
        var bestSets = training
            .Select(set => (Set: set, Estimate: calculator.BestEstimate([set.Log])))
            .Where(row => row.Estimate is not null)
            .GroupBy(row => row.Set.ExerciseId)
            .Select(rows => rows
                .OrderByDescending(row => PersonalRecord.AsStored(row.Estimate!.Value))
                .ThenBy(row => row.Set.PerformedAt)
                .First())
            .ToList();

        var blockStart = training.Min(set => set.PerformedAt);
        var exerciseIds = bestSets.Select(row => row.Set.ExerciseId).ToList();
        var maxima = (await db.OneRepMaxRecords
                .AsNoTracking()
                .Where(record => record.UserId == userId && exerciseIds.Contains(record.ExerciseId))
                .Select(record => new
                {
                    record.ExerciseId,
                    record.ValueKg,
                    record.Source,
                    record.RecordedAt,
                    record.WorkoutSessionId
                })
                .ToListAsync(cancellationToken))
            .Where(record => record.RecordedAt < blockStart
                             || (record.WorkoutSessionId is { } sessionId
                                 ? !sessionIds.Contains(sessionId)
                                 : record.Source == OneRepMaxSource.Manual || estimatesAreLinked))
            .ToLookup(record => record.ExerciseId);

        return bestSets
            .Select(row => new
            {
                row.Set.ExerciseId,
                row.Set.Exercise,
                Best = PersonalRecord.AsStored(row.Estimate!.Value),
                Previous = maxima[row.Set.ExerciseId]
                    .Where(record => record.RecordedAt < row.Set.PerformedAt)
                    .Max(record => (decimal?)record.ValueKg)
            })
            .Where(row => PersonalRecord.IsNew(row.Best, row.Previous))
            .OrderBy(row => row.Exercise)
            .Select(row => new BlockRecordDto
            {
                ExerciseId = row.ExerciseId,
                Exercise = row.Exercise,
                ValueKg = row.Best,
                PreviousKg = row.Previous!.Value
            })
            .ToList();
    }

    private sealed record BlockSet(
        Guid ExerciseId,
        string Exercise,
        int WeekNumber,
        bool IsDeload,
        DateTime PerformedAt,
        bool IsTimed,
        LoggedSet Log);
}
