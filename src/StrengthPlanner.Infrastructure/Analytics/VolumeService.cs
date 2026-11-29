using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.DTOs.Analytics;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.Analytics;

public class VolumeService : IVolumeService
{
    private readonly AppDbContext _db;
    private readonly VolumeLandmarkService _landmarks;
    private readonly WeeklyVolumeTargetResolver _weeklyTargets;

    public VolumeService(
        AppDbContext db,
        VolumeLandmarkService landmarks,
        WeeklyVolumeTargetResolver weeklyTargets)
    {
        _db = db;
        _landmarks = landmarks;
        _weeklyTargets = weeklyTargets;
    }

    public async Task<IReadOnlyList<WeeklyVolumeDto>> GetWeeklyVolumeAsync(
        Guid userId,
        Guid mesocycleId,
        int weekNumber,
        CancellationToken cancellationToken = default)
    {
        if (weekNumber <= 0)
        {
            throw new TrainingLogException(TrainingLogErrorType.Validation, "Week number must be greater than zero.");
        }

        var weekId = await _db.TrainingWeeks
            .AsNoTracking()
            .Where(week => week.MesocycleId == mesocycleId
                           && week.WeekNumber == weekNumber
                           && week.Mesocycle.UserId == userId)
            .Select(week => (Guid?)week.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (weekId is null)
        {
            throw new TrainingLogException(TrainingLogErrorType.NotFound, "Training week was not found.");
        }

        // Sabiranje se radi u memoriji jer stimulativni udeo živi kao domensko pravilo,
        // a ne kao izraz koji EF ume da prevede u SQL — bolje jedan izvor istine nego
        // isto pravilo napisano drugi put kao CASE.
        var contributions = await _db.SetLogs
            .AsNoTracking()
            .Where(set => set.ExercisePlan.WorkoutSession.TrainingWeek.MesocycleId == mesocycleId
                          && set.ExercisePlan.WorkoutSession.TrainingWeek.WeekNumber == weekNumber
                          && set.ExercisePlan.WorkoutSession.TrainingWeek.Mesocycle.UserId == userId)
            .SelectMany(set => set.ExercisePlan.Exercise.Muscles
                .Select(muscle => new
                {
                    muscle.MuscleGroupId,
                    muscle.Contribution,
                    set.Rir,
                    set.IsFailure
                }))
            .ToListAsync(cancellationToken);

        var volumeByMuscleGroupId = contributions
            .GroupBy(item => item.MuscleGroupId)
            .ToDictionary(
                group => group.Key,
                group => group.Sum(item =>
                    item.Contribution * StimulativeVolume.CreditFor(item.Rir, item.IsFailure)));

        var muscleNames = await _db.MuscleGroups
            .AsNoTracking()
            .ToDictionaryAsync(group => group.Id, group => group.Name, cancellationToken);
        var effective = await _landmarks.GetEffectiveAsync(userId, mesocycleId, cancellationToken);

        // Isti izvor iz koga balansiranje gadja cilj, da ekran i plan ne govore razlicito.
        var weeklyTargets = await _weeklyTargets.ResolveAsync(
            userId,
            weekId.Value,
            effective,
            cancellationToken);

        return effective
            .Select(entry =>
            {
                var sets = volumeByMuscleGroupId.GetValueOrDefault(entry.Key);
                var landmark = entry.Value;

                return new WeeklyVolumeDto
                {
                    Muscle = muscleNames.GetValueOrDefault(entry.Key, string.Empty),
                    Sets = sets,
                    Mev = landmark.Mev,
                    Mav = landmark.Mav,
                    Mrv = landmark.Mrv,
                    DefaultMev = landmark.SeedMev,
                    DefaultMav = landmark.SeedMav,
                    DefaultMrv = landmark.SeedMrv,
                    IsPersonal = landmark.IsPersonal,
                    WeekTargetSets = weeklyTargets.IsDeloadWeek
                        ? null
                        : weeklyTargets.ByMuscleGroupId.TryGetValue(entry.Key, out var target)
                            ? target.TargetSets
                            : null,
                    IsDeloadWeek = weeklyTargets.IsDeloadWeek,
                    Status = GetStatus(sets, landmark.Mev, landmark.Mrv)
                };
            })
            .OrderBy(dto => dto.Muscle)
            .ToList();
    }

    public async Task ResetLandmarksAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await AccountTrainingLock.AcquireAsync(_db, userId, cancellationToken);

        await _landmarks.ResetAsync(userId, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static string GetStatus(decimal sets, int mev, int mrv)
    {
        if (sets < mev)
        {
            return "below";
        }

        return sets > mrv ? "above" : "optimal";
    }
}
