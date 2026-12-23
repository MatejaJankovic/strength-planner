using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.DTOs.Mesocycles;
using StrengthPlanner.Application.DTOs.SetLogs;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Exercises;
using StrengthPlanner.Infrastructure.TrainingLogs;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.Mesocycles;

public class MesocycleService : IMesocycleService
{
    private readonly AppDbContext _db;

    public MesocycleService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<MesocycleSummaryDto>> GetAllAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _db.Mesocycles
            .AsNoTracking()
            .Where(mesocycle => mesocycle.UserId == userId)
            .OrderByDescending(mesocycle => mesocycle.StartDate)
            .Select(mesocycle => new MesocycleSummaryDto
            {
                Id = mesocycle.Id,
                Name = mesocycle.Name,
                Goal = mesocycle.Goal,
                StartDate = mesocycle.StartDate,
                DurationWeeks = mesocycle.DurationWeeks,
                PeriodizationModel = mesocycle.PeriodizationModel,
                IsActive = mesocycle.IsActive
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<MesocycleDto> GetActiveAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var mesocycle = await BuildDetailsQuery(userId)
            .FirstOrDefaultAsync(mesocycle => mesocycle.IsActive, cancellationToken);

        if (mesocycle is null)
        {
            throw new TrainingLogException(TrainingLogErrorType.NotFound, "Active mesocycle was not found.");
        }

        var weightStepOverrides = await WeightStepResolver.LoadOverridesAsync(_db, userId, cancellationToken);
        var bodyweightKg = await BodyweightPortionResolver.LoadBodyweightAsync(_db, userId, cancellationToken);
        return ToDto(mesocycle, weightStepOverrides, bodyweightKg);
    }

    public async Task<MesocycleDto> GetByIdAsync(
        Guid userId,
        Guid mesocycleId,
        CancellationToken cancellationToken = default)
    {
        var mesocycle = await BuildDetailsQuery(userId)
            .FirstOrDefaultAsync(item => item.Id == mesocycleId, cancellationToken);

        if (mesocycle is null)
        {
            throw new TrainingLogException(TrainingLogErrorType.NotFound, "Mesocycle was not found.");
        }

        var weightStepOverrides = await WeightStepResolver.LoadOverridesAsync(_db, userId, cancellationToken);
        var bodyweightKg = await BodyweightPortionResolver.LoadBodyweightAsync(_db, userId, cancellationToken);
        return ToDto(mesocycle, weightStepOverrides, bodyweightKg);
    }

    private IQueryable<Mesocycle> BuildDetailsQuery(Guid userId)
    {
        return _db.Mesocycles
            .AsNoTracking()
            .AsSplitQuery()
            .Include(mesocycle => mesocycle.Weeks)
                .ThenInclude(week => week.Sessions)
                    .ThenInclude(session => session.ExercisePlans)
                        .ThenInclude(plan => plan.Exercise)
            .Include(mesocycle => mesocycle.Weeks)
                .ThenInclude(week => week.Sessions)
                    .ThenInclude(session => session.ExercisePlans)
                        .ThenInclude(plan => plan.SetLogs)
            .Where(mesocycle => mesocycle.UserId == userId);
    }

    private static MesocycleDto ToDto(
        Mesocycle mesocycle,
        IReadOnlyDictionary<Guid, decimal> weightStepOverrides,
        decimal bodyweightKg)
    {
        return new MesocycleDto
        {
            Id = mesocycle.Id,
            Name = mesocycle.Name,
            Goal = mesocycle.Goal,
            StartDate = mesocycle.StartDate,
            DurationWeeks = mesocycle.DurationWeeks,
            PeriodizationModel = mesocycle.PeriodizationModel,
            IsActive = mesocycle.IsActive,
            Weeks = mesocycle.Weeks
                .OrderBy(week => week.WeekNumber)
                .Select(week => new TrainingWeekDto
                {
                    Id = week.Id,
                    WeekNumber = week.WeekNumber,
                    IsDeload = week.IsDeload,
                    IsAutoDeload = week.IsAutoDeload,
                    FatigueScore = week.FatigueScore,
                    Sessions = week.Sessions
                        .OrderBy(session => session.Date)
                        .ThenBy(session => session.DayLabel)
                        .Select(session => new WorkoutSessionDto
                        {
                            Id = session.Id,
                            WeekNumber = week.WeekNumber,
                            IsDeload = week.IsDeload,
                            IsAutoDeload = week.IsAutoDeload,
                            DayLabel = session.DayLabel,
                            Date = session.Date,
                            DoneAt = DoneAt(session),
                            Status = session.Status.ToString(),
                            ExercisePlans = session.ExercisePlans
                                .OrderBy(plan => plan.Order)
                                .Select(plan => new ExercisePlanDto
                                {
                                    Id = plan.Id,
                                    ExerciseId = plan.ExerciseId,
                                    ExerciseName = plan.Exercise.Name,
                                    ReplacedExerciseId = plan.ReplacedExerciseId,
                                    Order = plan.Order,
                                    TargetSets = plan.TargetSets,
                                    PrescribedSets = plan.PrescribedSets,
                                    RepRangeMin = plan.RepRangeMin,
                                    RepRangeMax = plan.RepRangeMax,
                                    SecondsMin = plan.SecondsMin,
                                    SecondsMax = plan.SecondsMax,
                                    ExerciseType = plan.Exercise.Type.ToString(),
                                    TargetRir = plan.TargetRir,
                                    TargetWeightKg = plan.TargetWeightKg,
                                    WeightStepKg = WeightStepResolver.Effective(
                                        weightStepOverrides,
                                        plan.ExerciseId,
                                        plan.Exercise.WeightStepKg),
                                    IsBodyweight =
                                        BodyweightLoad.PortionKg(bodyweightKg, plan.Exercise.BodyweightShare) > 0,
                                    BodyweightLoadKg =
                                        BodyweightLoad.PortionKg(bodyweightKg, plan.Exercise.BodyweightShare),
                                    SetLogs = plan.SetLogs
                                        .OrderBy(set => set.SetNumber)
                                        .Select(SetLogMapper.ToDto)
                                        .ToList()
                                })
                                .ToList()
                        })
                        .ToList()
                })
                .ToList()
        };
    }

    private static DateTime? DoneAt(WorkoutSession session)
    {
        return session.Status == SessionStatus.Completed
            ? HistoryDate.DoneAt(
                session.CompletedAt,
                session.ExercisePlans.SelectMany(plan => plan.SetLogs).Max(set => (DateTime?)set.PerformedAt))
            : null;
    }
}
