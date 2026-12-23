using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using StrengthPlanner.Application.DTOs.SetLogs;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.TrainingLogs;

public class SetLogService : ISetLogService
{
    private readonly AppDbContext _db;

    public SetLogService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<SetLogDto> AddSetAsync(
        Guid userId,
        Guid exercisePlanId,
        AddSetLogRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateSetInput(request.WeightKg, request.Rir, request.IsFailure);
        if (request.Id == Guid.Empty)
        {
            throw new TrainingLogException(TrainingLogErrorType.Validation, "The set id must not be empty.");
        }

        await using var transaction = await LockTrainingAsync(userId, cancellationToken);

        var planInfo = await _db.ExercisePlans
            .Where(plan => plan.Id == exercisePlanId
                           && plan.WorkoutSession.TrainingWeek.Mesocycle.UserId == userId)
            .Select(plan => new
            {
                SessionId = plan.WorkoutSessionId,
                plan.WorkoutSession.Status,
                plan.ExerciseId,
                plan.RepRangeMin,
                InSeconds = plan.SecondsMin != null,
                plan.Exercise.BodyweightShare
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (planInfo is null)
        {
            throw new TrainingLogException(TrainingLogErrorType.NotFound, "Exercise plan was not found.");
        }

        // A repeated request is answered before anything else is asked of it: the set it carries is stored, and
        // refusing it because the workout has been finished since would tell the phone it was never saved.
        if (request.Id is { } requestedId)
        {
            var stored = await _db.SetLogs
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    set => set.Id == requestedId && set.ExercisePlanId == exercisePlanId,
                    cancellationToken);
            if (stored is not null)
            {
                return ToDto(stored);
            }

            // The id is the primary key of every account's sets, so one that is taken anywhere cannot be used.
            // Only whether it exists is read.
            if (await _db.SetLogs.IgnoreQueryFilters().AnyAsync(set => set.Id == requestedId, cancellationToken))
            {
                throw new TrainingLogException(TrainingLogErrorType.Conflict, "This set id is already in use.");
            }
        }

        if (request.ExerciseId is { } exerciseId && exerciseId != planInfo.ExerciseId)
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Conflict,
                "The exercise in this slot has been changed since the set was done.");
        }

        ValidateUnit(planInfo.InSeconds, request.Reps, request.Seconds, request.Rir, request.IsFailure);

        var correction = await EnsureSessionIsEditableAsync(
            userId,
            planInfo.SessionId,
            planInfo.Status,
            cancellationToken);

        var lastSetNumber = await _db.SetLogs
            .Where(set => set.ExercisePlanId == exercisePlanId)
            .Select(set => (int?)set.SetNumber)
            .MaxAsync(cancellationToken) ?? 0;

        // Izdržaj nema donju granicu ponavljanja od koje bi se otkaz izveo.
        var isFailure = !planInfo.InSeconds && WorkingSet.ImpliesFailure(
            request.Reps, request.Rir, planInfo.RepRangeMin, request.IsFailure);

        // Deo telesne mase se SNIMA pri upisu, a ne računa kasnije: kilogram promenjen u
        // profilu ne sme da menja e1RM, tonažu i umor iz serija koje su već odrađene.
        var bodyweightLoadKg = planInfo.BodyweightShare <= 0
            ? 0m
            : BodyweightLoad.PortionKg(
                await _db.Profiles
                    .AsNoTracking()
                    .Where(profile => profile.UserId == userId)
                    .Select(profile => (decimal?)profile.BodyweightKg)
                    .FirstOrDefaultAsync(cancellationToken) ?? 0m,
                planInfo.BodyweightShare);

        var setLog = new SetLog
        {
            Id = request.Id ?? Guid.NewGuid(),
            ExercisePlanId = exercisePlanId,
            SetNumber = lastSetNumber + 1,
            WeightKg = request.WeightKg,
            Reps = request.Reps,
            Seconds = request.Seconds,
            // Rir stays exactly as sent: ValidateSetInput already rejects an explicit
            // otkaz with Rir > 0, and the implied case in ImpliesFailure only fires when
            // Rir is already 0, so there is never a request.Rir to normalize away here.
            Rir = request.Rir,
            IsFailure = isFailure,
            BodyweightLoadKg = bodyweightLoadKg,
            PerformedAt = correction is null
                ? LoggedSetTime.PerformedAt(DateTime.UtcNow, request.AgeSeconds)
                : await CorrectionTimeAsync(planInfo.SessionId, cancellationToken)
        };

        _db.SetLogs.Add(setLog);

        // The flag goes in the same save as the set: a failure between the two would leave a
        // changed set that is never offered for recalculation.
        if (correction == CorrectionMode.Recalculate)
        {
            var session = await _db.WorkoutSessions.FirstAsync(
                candidate => candidate.Id == planInfo.SessionId,
                cancellationToken);
            session.RevisionPending = true;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await CommitAsync(transaction, cancellationToken);

        return ToDto(setLog);
    }

    public async Task<SetLogDto> UpdateSetAsync(
        Guid userId,
        Guid setLogId,
        UpdateSetLogRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateSetInput(request.WeightKg, request.Rir, request.IsFailure);

        await using var transaction = await LockTrainingAsync(userId, cancellationToken);

        var setLog = await _db.SetLogs
            .Include(set => set.ExercisePlan.WorkoutSession)
            .FirstOrDefaultAsync(
                set => set.Id == setLogId
                       && set.ExercisePlan.WorkoutSession.TrainingWeek.Mesocycle.UserId == userId,
                cancellationToken);

        if (setLog is null)
        {
            throw new TrainingLogException(TrainingLogErrorType.NotFound, "Set log was not found.");
        }

        var inSeconds = setLog.ExercisePlan.SecondsMin is not null;
        ValidateUnit(inSeconds, request.Reps, request.Seconds, request.Rir, request.IsFailure);

        var correction = await EnsureSessionIsEditableAsync(
            userId,
            setLog.ExercisePlan.WorkoutSessionId,
            setLog.ExercisePlan.WorkoutSession.Status,
            cancellationToken);

        var isFailure = !inSeconds && WorkingSet.ImpliesFailure(
            request.Reps, request.Rir, setLog.ExercisePlan.RepRangeMin, request.IsFailure);

        // BodyweightLoadKg se namerno ne dira: izmena ispravlja ponavljanja, RIR ili dodatu
        // težinu, a telesna masa tog dana je ostala ista.
        setLog.WeightKg = request.WeightKg;
        setLog.Reps = request.Reps;
        setLog.Seconds = request.Seconds;
        setLog.Rir = request.Rir;
        setLog.IsFailure = isFailure;

        if (correction == CorrectionMode.Recalculate)
        {
            setLog.ExercisePlan.WorkoutSession.RevisionPending = true;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await CommitAsync(transaction, cancellationToken);

        return ToDto(setLog);
    }

    public async Task DeleteSetAsync(
        Guid userId,
        Guid setLogId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await LockTrainingAsync(userId, cancellationToken);

        var setLog = await _db.SetLogs
            .Include(set => set.ExercisePlan.WorkoutSession)
            .FirstOrDefaultAsync(
                set => set.Id == setLogId
                       && set.ExercisePlan.WorkoutSession.TrainingWeek.Mesocycle.UserId == userId,
                cancellationToken);

        if (setLog is null)
        {
            throw new TrainingLogException(TrainingLogErrorType.NotFound, "Set log was not found.");
        }

        var correction = await EnsureSessionIsEditableAsync(
            userId,
            setLog.ExercisePlan.WorkoutSessionId,
            setLog.ExercisePlan.WorkoutSession.Status,
            cancellationToken);

        if (correction == CorrectionMode.Recalculate)
        {
            setLog.ExercisePlan.WorkoutSession.RevisionPending = true;
        }

        _db.SetLogs.Remove(setLog);
        await _db.SaveChangesAsync(cancellationToken);
        await CommitAsync(transaction, cancellationToken);
    }

    /// <summary>
    /// A set is written under the same lock as finishing, correcting and changing a workout, taken before
    /// anything is read: otherwise a set could slip in beside a completion that had already counted the sets, or
    /// two sets of one account could take the same number. Null when the caller's transaction already holds it.
    /// </summary>
    private async Task<IDbContextTransaction?> LockTrainingAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (_db.Database.CurrentTransaction is not null)
        {
            return null;
        }

        var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await AccountTrainingLock.AcquireAsync(_db, userId, cancellationToken);
        return transaction;
    }

    private static Task CommitAsync(IDbContextTransaction? transaction, CancellationToken cancellationToken) =>
        transaction?.CommitAsync(cancellationToken) ?? Task.CompletedTask;

    /// <summary>
    /// A finished workout accepts sets only while it can still be corrected (see
    /// <see cref="SessionCorrection"/>). Returns how the correction will be applied, or null
    /// when the session is not a finished one.
    /// </summary>
    private async Task<CorrectionMode?> EnsureSessionIsEditableAsync(
        Guid userId,
        Guid sessionId,
        SessionStatus status,
        CancellationToken cancellationToken)
    {
        if (status != SessionStatus.Completed)
        {
            EnsureSessionIsEditable(status);
            return null;
        }

        var window = await SessionCorrectionResolver.ResolveAsync(_db, userId, sessionId, cancellationToken);
        if (window is { IsOpen: true })
        {
            return window.Mode;
        }

        throw new TrainingLogException(
            TrainingLogErrorType.Conflict,
            window?.BlockedBy switch
            {
                CorrectionBlock.NextWorkoutStarted =>
                    "The same day of the next week has already been started, so this workout can no longer be corrected.",
                CorrectionBlock.NextBlockOpened =>
                    "The next block was generated from this workout, so it can no longer be corrected.",
                _ => "Completed workout sessions cannot be modified."
            });
    }

    /// <summary>
    /// Serije se ne mogu menjati kad od sesije više ništa ne preostaje.
    ///
    /// Završena: progresija je već izračunata i naknadne izmene bi narušile istoriju.
    /// Preskočena: nedelja je na osnovu nje već zatvorena — ocenjena za umor, a možda je i
    /// sledeći blok plana generisan. Serija upisana posle toga bi bila rad koji nijedan
    /// obračun nije video. Trening se prvo vraća na plan, pa se loguje.
    /// </summary>
    /// <summary>
    /// When a set added while correcting a finished workout is stamped as having been done: the
    /// workout's own last set. Stamping it with now would move an old workout to today, because a
    /// workout finished before completion times were stored is dated by its last set (history,
    /// <see cref="HistoryDate"/>); one with a completion time keeps it, and the same time is used
    /// there too so the set does not land after the workout it belongs to.
    /// </summary>
    private async Task<DateTime> CorrectionTimeAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var lastSetAt = await _db.SetLogs
            .Where(set => set.ExercisePlan.WorkoutSessionId == sessionId)
            .Select(set => (DateTime?)set.PerformedAt)
            .MaxAsync(cancellationToken);

        return lastSetAt ?? DateTime.UtcNow;
    }

    private static void EnsureSessionIsEditable(SessionStatus status)
    {
        // Planiran trening ne prima serije. Ekran polja zaključava, ali do #177 trening nije mogao da se
        // vrati iz „u toku“ na plan; sada može („Otkaži početak“), pa bi serija poslata u tom trenutku,
        // ili kasnije iz reda drugog uređaja, završila u treningu koji je vraćen na plan.
        if (status == SessionStatus.Planned)
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Conflict,
                "A workout that has not been started cannot take sets. Start it first.");
        }

        if (!SessionLifecycle.IsSettled(status))
        {
            return;
        }

        throw new TrainingLogException(
            TrainingLogErrorType.Conflict,
            status == SessionStatus.Skipped
                ? "A skipped workout must be put back on the plan before sets can be logged."
                : "Completed workout sessions cannot be modified.");
    }

    /// <summary>
    /// The plan decides the unit of its sets, not the exercise: a workout started before its exercise became one done
    /// for time is finished in repetitions. A set in the other unit is refused, because every rule that reads it
    /// would read zero.
    /// </summary>
    private static void ValidateUnit(bool inSeconds, int reps, int? seconds, int rir, bool isFailure)
    {
        if (!inSeconds)
        {
            if (seconds is not null)
            {
                throw new TrainingLogException(TrainingLogErrorType.Validation, "This exercise is logged in repetitions.");
            }

            if (reps <= 0)
            {
                throw new TrainingLogException(TrainingLogErrorType.Validation, "Reps must be greater than zero.");
            }

            return;
        }

        if (seconds is not (>= 1 and <= TrainingConstants.MaxHoldSeconds))
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Validation,
                $"This exercise is logged in seconds, from 1 to {TrainingConstants.MaxHoldSeconds}.");
        }

        if (reps != 0 || rir != 0 || isFailure)
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Validation,
                "A set done for time has no repetitions, no reps in reserve and no failure.");
        }
    }

    private static void ValidateSetInput(decimal weightKg, int rir, bool isFailure)
    {
        if (weightKg < 0)
        {
            throw new TrainingLogException(TrainingLogErrorType.Validation, "Weight must be greater than or equal to zero.");
        }

        if (rir is < 0 or > 5)
        {
            throw new TrainingLogException(TrainingLogErrorType.Validation, "RIR must be between 0 and 5.");
        }

        if (isFailure && rir > 0)
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Validation,
                "A set taken to failure cannot have reps in reserve.");
        }
    }

    private static SetLogDto ToDto(SetLog setLog)
    {
        return SetLogMapper.ToDto(setLog);
    }
}
