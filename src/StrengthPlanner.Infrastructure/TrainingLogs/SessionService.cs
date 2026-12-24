using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using StrengthPlanner.Application.DTOs.Mesocycles;
using StrengthPlanner.Application.DTOs.Sessions;
using StrengthPlanner.Application.DTOs.SetLogs;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Analytics;
using StrengthPlanner.Infrastructure.Exercises;
using StrengthPlanner.Infrastructure.Mesocycles;
using StrengthPlanner.Infrastructure.Notes;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.TrainingLogs;

public class SessionService : ISessionService
{
    private readonly AppDbContext _db;
    private readonly DeloadService _deloads;
    private readonly IMacrocycleService _macrocycles;
    private readonly SessionOutcomes _outcomes;
    private readonly ISessionRevisionService? _revisions;
    private readonly WeekConsequences _week;
    private readonly E1RmCalculator _e1RmCalculator = new();

    public SessionService(
        AppDbContext db,
        VolumeLandmarkService volumeLandmarks,
        DeloadService deloads,
        WeeklySetPlanner setPlanner,
        IMacrocycleService macrocycles,
        ISessionRevisionService? revisions = null)
    {
        _db = db;
        _revisions = revisions;
        _deloads = deloads;
        _macrocycles = macrocycles;
        _outcomes = new SessionOutcomes(db);
        _week = new WeekConsequences(volumeLandmarks, deloads, setPlanner);
    }

    public async Task<WorkoutSessionDto> GetByIdAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var session = await BuildSessionDetailsQuery(userId)
            .FirstOrDefaultAsync(workoutSession => workoutSession.Id == sessionId, cancellationToken);

        if (session is null)
        {
            throw new TrainingLogException(TrainingLogErrorType.NotFound, "Workout session was not found.");
        }

        return await ToDtoAsync(userId, session, cancellationToken);
    }

    public async Task<WorkoutSessionDto> StartAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        // Starting the same day of the next week ends the time in which the finished one can be corrected. It waits
        // for a set being written into that one: otherwise the set could be stored after the pending correction had
        // been looked for and before the window closed, and nothing would ever be calculated from it.
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await AccountTrainingLock.AcquireAsync(_db, userId, cancellationToken);

        await ApplyPendingCorrectionsAsync(userId, sessionId, cancellationToken);

        var session = await _db.WorkoutSessions
            .Include(workoutSession => workoutSession.TrainingWeek)
                .ThenInclude(week => week.Mesocycle)
            .FirstOrDefaultAsync(
                workoutSession => workoutSession.Id == sessionId
                                  && workoutSession.TrainingWeek.Mesocycle.UserId == userId,
                cancellationToken);

        if (session is null)
        {
            throw new TrainingLogException(TrainingLogErrorType.NotFound, "Workout session was not found.");
        }

        if (session.Status == SessionStatus.Completed)
        {
            throw new TrainingLogException(TrainingLogErrorType.Conflict, "Completed workout sessions cannot be started again.");
        }

        // Preskočen trening se ne pokreće prećutno. Nedelja je na osnovu njega već
        // zatvorena, pa je „predomislio sam se" odluka koja ima svoje dugme — inače bi
        // start na preskočenom treningu vratio 200 i ne bi promenio ništa.
        if (session.Status == SessionStatus.Skipped)
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Conflict,
                "A skipped workout must be put back on the plan before it can be started.");
        }

        if (session.Status == SessionStatus.Planned)
        {
            session.Status = SessionStatus.InProgress;
            await _db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        var detailedSession = await BuildSessionDetailsQuery(userId)
            .FirstAsync(workoutSession => workoutSession.Id == sessionId, cancellationToken);

        return await ToDtoAsync(userId, detailedSession, cancellationToken);
    }

    public async Task<WorkoutSessionDto> SkipAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await AccountTrainingLock.AcquireAsync(_db, userId, cancellationToken);

        await ApplyPendingCorrectionsAsync(userId, sessionId, cancellationToken);

        var session = await LoadForLifecycleChangeAsync(userId, sessionId, cancellationToken);

        if (!SessionLifecycle.CanSkip(session.Status))
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Conflict,
                "Only a workout that has not been started can be skipped.");
        }

        await SettleAsSkippedAsync(
            userId,
            sessionId,
            session.TrainingWeek.MesocycleId,
            SessionStatus.Planned,
            "Only a workout that has not been started can be skipped.",
            transaction,
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return await ReadBackAsync(userId, sessionId, cancellationToken);
    }

    public async Task<WorkoutSessionDto> CancelStartAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        // Pod istim zaključavanjem pod kojim se upisuju serije: provera „nema serija“ i vraćanje na
        // plan ne smeju da propuste seriju upisanu između njih.
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await AccountTrainingLock.AcquireAsync(_db, userId, cancellationToken);

        var session = await LoadForLifecycleChangeAsync(userId, sessionId, cancellationToken);
        var hasLoggedSets = await HasLoggedSetsAsync(sessionId, cancellationToken);

        if (!SessionLifecycle.CanCancelStart(session.Status, hasLoggedSets))
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Conflict,
                hasLoggedSets
                    ? "A workout with logged sets cannot go back to the plan. Finish it, or delete its sets first."
                    : "Only a workout in progress can go back to the plan.");
        }

        // Zaključavanje već zatvara trku sa upisom serije; uslov je druga linija odbrane, pa se i
        // njegov neuspeh prijavljuje kao 409, a ne kao uspeh koji ništa nije promenio.
        var returned = await _db.WorkoutSessions
            .Where(candidate => candidate.Id == sessionId
                                && candidate.Status == SessionStatus.InProgress
                                && !candidate.ExercisePlans.Any(plan => plan.SetLogs.Any()))
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(candidate => candidate.Status, SessionStatus.Planned),
                cancellationToken);

        if (returned == 0)
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Conflict,
                "A workout with logged sets cannot go back to the plan. Finish it, or delete its sets first.");
        }

        await UndoOneSessionSwapsAsync(sessionId, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return await ReadBackAsync(userId, sessionId, cancellationToken);
    }

    /// <summary>
    /// Settles a session that produced nothing as skipped: by the lifter's choice (<see cref="SkipAsync"/>)
    /// or by finishing it without a single set (<see cref="CompleteAsync"/>).
    /// </summary>
    private async Task<(DeloadOutcome? AutoDeload, MacrocycleAdvance? NextBlock)> SettleAsSkippedAsync(
        Guid userId,
        Guid sessionId,
        Guid mesocycleId,
        SessionStatus from,
        string refusal,
        IDbContextTransaction transaction,
        CancellationToken cancellationToken)
    {
        // Uslovni UPDATE, isto kao kod završetka: čitanje bez zaključavanja ne sprečava da
        // dva zahteva oba prođu, a sve ispod sme da se odigra tačno jednom.
        var claimed = await _db.WorkoutSessions
            .Where(candidate => candidate.Id == sessionId && candidate.Status == from)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(candidate => candidate.Status, SessionStatus.Skipped),
                cancellationToken);

        if (claimed == 0)
        {
            throw new TrainingLogException(TrainingLogErrorType.Conflict, refusal);
        }

        // Trening završen bez ijedne serije nosi i zamene samo za njega. Preskočen trening prepisuje
        // osvežavanje posle novog maksimuma, po vežbi plana, pa bi zapamćena težina vežbe bloka zastarela
        // (druga provera #185). Zamena se zato poništava ovde, a ne tek kad se trening vrati na plan.
        await UndoOneSessionSwapsAsync(sessionId, cancellationToken);

        // Granice volumena se NE obračunavaju: preskakanje nikada ne može da nedelju učini
        // u celosti odrađenom, a nedelja sa rupom o potrebnom volumenu ne govori ništa.
        //
        // Ocena umora i prelazak na sledeći blok se pokreću, jer oba pitaju da li je nešto
        // preostalo — a sada ne preostaje. To je cela poenta ove operacije.
        var autoDeload = await _deloads.EvaluatePendingWeeksAsync(userId, mesocycleId, cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);

        var nextBlock = await AdvanceBlockIfFinishedAsync(userId, mesocycleId, DateTime.UtcNow, transaction, cancellationToken);

        return (autoDeload, nextBlock);
    }

    private Task<bool> HasLoggedSetsAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return _db.SetLogs.AnyAsync(set => set.ExercisePlan.WorkoutSessionId == sessionId, cancellationToken);
    }

    public async Task<WorkoutSessionDto> UnskipAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var session = await LoadForLifecycleChangeAsync(userId, sessionId, cancellationToken);

        if (!SessionLifecycle.CanUnskip(session.Status))
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Conflict,
                "Only a skipped workout can be put back on the plan.");
        }

        // Ništa se ne poništava unazad. Auto-deload koji je nedelja u međuvremenu dobila
        // ostaje, i sledeći blok koji je generisan ostaje — oba su se desila zato što u tom
        // trenutku zaista nije bilo šta da se čeka, i oba su upisana u istoriju vežbača.
        // Vraćanje treninga na plan znači da će se odraditi, ne da se prošlost prepisuje.
        // Preskočen trening nema zamenu samo za jedan trening: poništava se kad se trening zabeleži kao
        // preskočen (SettleAsSkippedAsync), pa ovde nema šta da se vraća.
        await _db.WorkoutSessions
            .Where(candidate => candidate.Id == sessionId && candidate.Status == SessionStatus.Skipped)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(candidate => candidate.Status, SessionStatus.Planned),
                cancellationToken);

        return await ReadBackAsync(userId, sessionId, cancellationToken);
    }

    /// <summary>
    /// Trening koji se vraća na plan ili se beleži kao preskočen vraća i vežbe bloka koje su u njemu bile
    /// zamenjene samo za njega (<see cref="OneSessionSwaps"/>). Nedelja se ne balansira ponovo: zamena u
    /// treningu u toku nije ušla u raspodelu serija, a otkazan početak je ionako ne pokreće.
    /// </summary>
    private Task UndoOneSessionSwapsAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return OneSessionSwaps.UndoAsync(_db, sessionId, cancellationToken);
    }

    /// <summary>
    /// Generiše sledeći blok plana kada od tekućeg više ništa ne preostaje.
    ///
    /// Ide poslednje, i njegov neuspeh ne sme da obori operaciju koja ga je pokrenula.
    /// Generator odbija šablon kome neka vežba više ne postoji (obrisana lična vežba,
    /// promenjen seed), a kako se sve dešava u istoj transakciji, izuzetak bi poništio i
    /// status sesije i e1RM zapise — pa vežbač svoj trening ne bi mogao da završi nikada,
    /// zbog usputne pogodnosti. Blok ostaje negenerisan i biće preuzet pri sledećem čitanju
    /// plana.
    ///
    /// Povratak na savepoint, a ne samo hvatanje izuzetka: da je pukla neka SQL naredba,
    /// cela transakcija bi u PostgreSQL-u bila u prekinutom stanju i commit bi svejedno pao.
    /// </summary>
    private async Task<MacrocycleAdvance?> AdvanceBlockIfFinishedAsync(
        Guid userId,
        Guid mesocycleId,
        DateTime now,
        IDbContextTransaction transaction,
        CancellationToken cancellationToken)
    {
        const string advanceSavepoint = "before_block_advance";
        await transaction.CreateSavepointAsync(advanceSavepoint, cancellationToken);

        try
        {
            var advance = await _macrocycles.AdvanceIfFinishedAsync(
                userId,
                mesocycleId,
                now,
                cancellationToken);

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.ReleaseSavepointAsync(advanceSavepoint, cancellationToken);

            return advance;
        }
        catch (MesocycleGenerationException)
        {
            await transaction.RollbackToSavepointAsync(advanceSavepoint, cancellationToken);
            return null;
        }
    }

    /// <summary>
    /// A correction the lifter left unsaved is saved before anything that would use the sets up.
    /// Starting the next workout of the same day closes the window, and finishing or skipping
    /// the last workout of a block opens the next block from the estimates. Without this the
    /// sets would be changed and nothing built from them would be, and no later request could
    /// ever save the correction.
    /// </summary>
    private async Task ApplyPendingCorrectionsAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        if (_revisions is null)
        {
            return;
        }

        var mesocycleId = await _db.WorkoutSessions
            .AsNoTracking()
            .Where(session => session.Id == sessionId && session.TrainingWeek.Mesocycle.UserId == userId)
            .Select(session => (Guid?)session.TrainingWeek.MesocycleId)
            .FirstOrDefaultAsync(cancellationToken);

        if (mesocycleId is not null)
        {
            await _revisions.ApplyPendingAsync(userId, mesocycleId.Value, cancellationToken);
        }
    }

    private async Task<WorkoutSession> LoadForLifecycleChangeAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        var session = await _db.WorkoutSessions
            .AsNoTracking()
            .Include(workoutSession => workoutSession.TrainingWeek)
            .FirstOrDefaultAsync(
                workoutSession => workoutSession.Id == sessionId
                                  && workoutSession.TrainingWeek.Mesocycle.UserId == userId,
                cancellationToken);

        if (session is null)
        {
            throw new TrainingLogException(TrainingLogErrorType.NotFound, "Workout session was not found.");
        }

        return session;
    }

    private async Task<WorkoutSessionDto> ReadBackAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        var session = await BuildSessionDetailsQuery(userId)
            .FirstAsync(workoutSession => workoutSession.Id == sessionId, cancellationToken);

        return await ToDtoAsync(userId, session, cancellationToken);
    }

    public async Task<CompleteSessionResultDto> CompleteAsync(
        Guid userId,
        Guid sessionId,
        int? perceivedFatigue,
        CancellationToken cancellationToken = default)
    {
        if (perceivedFatigue is { } rating && !SubjectiveFatigue.IsValid(rating))
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Validation,
                $"Fatigue rating must be {SubjectiveFatigue.MinRating} to {SubjectiveFatigue.MaxRating}.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await AccountTrainingLock.AcquireAsync(_db, userId, cancellationToken);

        await ApplyPendingCorrectionsAsync(userId, sessionId, cancellationToken);

        // Trening bez ijedne serije se ne završava nego beleži kao preskočen (G3). Završen bi se
        // brojao kao odrađen, pa bi nedelja učila granice volumena kao da je odrađena u celosti.
        var emptyInProgress = await _db.WorkoutSessions
            .AsNoTracking()
            .Where(candidate => candidate.Id == sessionId
                                && candidate.TrainingWeek.Mesocycle.UserId == userId
                                && candidate.Status == SessionStatus.InProgress)
            .Select(candidate => new { candidate.TrainingWeek.MesocycleId })
            .FirstOrDefaultAsync(cancellationToken);

        if (emptyInProgress is not null
            && SessionLifecycle.StatusOnFinish(await HasLoggedSetsAsync(sessionId, cancellationToken))
               == SessionStatus.Skipped)
        {
            var (emptyDeload, emptyNextBlock) = await SettleAsSkippedAsync(
                userId,
                sessionId,
                emptyInProgress.MesocycleId,
                SessionStatus.InProgress,
                CompletionRefusal(SessionStatus.Completed),
                transaction,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return CompletionResults.Skipped(sessionId, emptyDeload, emptyNextBlock);
        }

        var session = await ClaimForCompletionAsync(userId, sessionId, cancellationToken);
        var now = DateTime.UtcNow;

        var nextPlans = await _outcomes.LoadNextPlansAsync(userId, session, cancellationToken);

        // Status je već upisan uslovnim UPDATE-om; ovo samo usklađuje učitanu instancu
        // sa bazom da bi DTO ispod prijavio tačno stanje.
        session.Status = SessionStatus.Completed;
        session.CompletedAt = now;

        // Odgovor se upisuje ovde, uz završetak, a ne naknadnim pozivom: ocena umora nedelje se računa kad se
        // završi njen poslednji trening, i odgovor iz tog treninga mora da bude u bazi do tada.
        session.PerceivedFatigue = perceivedFatigue;

        var outcome = await _outcomes.ApplyAsync(
            userId, session, nextPlans, now, isCorrection: false, cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);

        var autoDeload = await _week.CloseAsync(userId, session.TrainingWeek.MesocycleId, now, cancellationToken);

        // Rezime se zaključuje TEK ovde: sve do ovog trenutka je moglo da prepiše težinu
        // naredne nedelje — progresija, pravilo za narednu nedelju, pa i auto-deload.
        outcome.Settle();

        // Sve što se tiče samog treninga mora da bude upisano pre prelaska na sledeći
        // blok — generator ispod poziva svoj SaveChanges, pa se na njega ne oslanjamo. Ovaj
        // upis je i preduslov balansiranja ispod: ono pita bazu koje su nedelje deload, a
        // DeloadService pretvaranje nedelje ostavlja u change trackeru (vidi
        // WeekConsequences.RebalanceAsync).
        await _db.SaveChangesAsync(cancellationToken);

        var volumeAdjustments = await _week.RebalanceAsync(
            userId,
            session.TrainingWeek.MesocycleId,
            session.TrainingWeek.Mesocycle.SetAllocation,
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);

        // Kada je ovim treningom ceo blok zaokružen, sledeći iz plana se generiše odmah,
        // od 1RM vrednosti koje važe sada. Ide poslednje: tek posle progresije i deload-a
        // je stanje bloka konačno.
        //
        // Neuspeh ovde ne sme da obori završetak treninga. Generator odbija šablon kome
        // neka vežba više ne postoji (obrisana custom vežba, promenjen seed), a kako se
        // ovo dešava u istoj transakciji, izuzetak bi poništio i status sesije i e1RM
        // zapise — pa korisnik svoj trening ne bi mogao da završi nikada, zbog usputne
        // pogodnosti. Blok ostaje negenerisan i biće preuzet pri sledećem pokušaju.
        var nextBlock = await AdvanceBlockIfFinishedAsync(
            userId,
            session.TrainingWeek.MesocycleId,
            now,
            transaction,
            cancellationToken);

        var totals = await WorkoutComparison.LoadAsync(_db, userId, session, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return CompletionResults.Build(session, outcome, totals, autoDeload, volumeAdjustments, nextBlock);
    }

    /// <summary>
    /// Loads the session and takes it over for completion.
    ///
    /// Only a workout that is in progress can be completed. A planned one has not been started
    /// (and would be completed with no sets, writing a week's worth of consequences from
    /// nothing), and a skipped one is an answer the lifter gave: completing it behind the
    /// screen's back would turn that answer into a finished workout. Both are refused, as the
    /// screen never offers either.
    ///
    /// The check on the status is only a quick exit: a read without a lock does not stop two
    /// simultaneous requests from both passing it. The conditional UPDATE claims the session
    /// atomically — the second request waits its turn and gets zero rows, so progression, the
    /// e1RM records and the volume limits are counted exactly once.
    /// </summary>
    private async Task<WorkoutSession> ClaimForCompletionAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        var session = await _db.WorkoutSessions
            .Include(workoutSession => workoutSession.TrainingWeek)
                .ThenInclude(week => week.Mesocycle)
            .Include(workoutSession => workoutSession.ExercisePlans)
                .ThenInclude(plan => plan.Exercise)
            .Include(workoutSession => workoutSession.ExercisePlans)
                .ThenInclude(plan => plan.SetLogs)
            .Include(workoutSession => workoutSession.ExercisePlans)
                .ThenInclude(plan => plan.ReplacedExercise)
            .FirstOrDefaultAsync(
                workoutSession => workoutSession.Id == sessionId
                                  && workoutSession.TrainingWeek.Mesocycle.UserId == userId,
                cancellationToken);

        if (session is null)
        {
            throw new TrainingLogException(TrainingLogErrorType.NotFound, "Workout session was not found.");
        }

        if (session.Status != SessionStatus.InProgress)
        {
            throw new TrainingLogException(TrainingLogErrorType.Conflict, CompletionRefusal(session.Status));
        }

        var claimed = await _db.WorkoutSessions
            .Where(candidate => candidate.Id == sessionId && candidate.Status == SessionStatus.InProgress)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(candidate => candidate.Status, SessionStatus.Completed),
                cancellationToken);

        if (claimed == 0)
        {
            // Status se promenio između čitanja i upisa; poruka se čita iz istog mesta kao gore.
            var current = await _db.WorkoutSessions
                .AsNoTracking()
                .Where(candidate => candidate.Id == sessionId)
                .Select(candidate => candidate.Status)
                .FirstAsync(cancellationToken);

            throw new TrainingLogException(TrainingLogErrorType.Conflict, CompletionRefusal(current));
        }

        return session;
    }

    private static string CompletionRefusal(SessionStatus status)
    {
        return status switch
        {
            SessionStatus.Completed => "Workout session is already completed.",
            SessionStatus.Skipped => "A skipped workout cannot be completed.",
            _ => "A workout that has not been started cannot be completed."
        };
    }

    /// <summary>Body mass the exercises of this session carry for the lifter right now.</summary>
    /// <summary>
    /// Jedini put od sesije do njenog DTO-a.
    ///
    /// Tri čitanja su ranije sama sastavljala isti poziv, i to je tačno oblik greške iz
    /// devete runde (<c>SetLogDto</c>, građen na tri mesta, gde je nova kolona stigla do
    /// dva): ručno sastavljanje ne mora da bude potpuno, pa se prevodi i tipizira i kad
    /// jedno mesto zaostane.
    /// </summary>
    private async Task<WorkoutSessionDto> ToDtoAsync(
        Guid userId,
        WorkoutSession session,
        CancellationToken cancellationToken)
    {
        var weightStepOverrides = await WeightStepResolver.LoadOverridesAsync(_db, userId, cancellationToken);
        var portions = await ResolvePortionsAsync(userId, session, cancellationToken);

        // Nedelje bloka se čitaju posebno: Include od nedelje do bloka i nazad do njegovih
        // nedelja je ciklus, a njega EF u upitu bez praćenja odbija.
        var weeks = await _db.TrainingWeeks
            .AsNoTracking()
            .Where(week => week.MesocycleId == session.TrainingWeek.MesocycleId
                           && week.Mesocycle.UserId == userId)
            .Select(week => new { week.WeekNumber, week.IsDeload })
            .ToListAsync(cancellationToken);
        var isLastTrainingWeek = CalibrationSet.IsLastTrainingWeek(
            session.TrainingWeek.WeekNumber,
            session.TrainingWeek.IsDeload,
            weeks.Select(week => (week.WeekNumber, week.IsDeload)));

        var dto = ToDto(
            session,
            weightStepOverrides,
            portions,
            await ResolveEstimatedTargetsAsync(userId, session, portions, weightStepOverrides, cancellationToken),
            isLastTrainingWeek);

        // Beleške uz vežbe čitaju se posebno: vezane su za vežbu i korisnika, a ne za plan.
        var exerciseNotes = await ExerciseNoteResolver.ResolveAsync(
            _db,
            userId,
            session.ExercisePlans.Select(plan => plan.ExerciseId).Distinct().ToList(),
            cancellationToken);
        foreach (var planDto in dto.ExercisePlans)
        {
            planDto.ExerciseNote = exerciseNotes.GetValueOrDefault(planDto.ExerciseId);
        }

        // Prošli put i cilj po seriji vode trening koji je pred lifterom. Na završenom treningu bi
        // „prošli put" mogao da bude neki kasniji, pa se tamo ne prikazuje.
        if (session.Status is SessionStatus.Planned or SessionStatus.InProgress)
        {
            var lastPerformances = await LastPerformanceResolver.ResolveAsync(
                _db,
                userId,
                session.Id,
                session.TrainingWeek.MesocycleId,
                session.DayLabel,
                session.ExercisePlans.Select(plan => plan.ExerciseId).Distinct().ToList(),
                session.ExercisePlans
                    .Where(plan => plan.SecondsMin is not null)
                    .Select(plan => plan.ExerciseId)
                    .Distinct()
                    .ToList(),
                cancellationToken);
            foreach (var planDto in dto.ExercisePlans)
            {
                if (lastPerformances.TryGetValue(planDto.ExerciseId, out var lastSets))
                {
                    planDto.LastPerformance = ToLastPerformance(planDto, lastSets, dto.AsksForMore);
                }
            }
        }

        // Samo završen trening ima prozor ispravke; za ostale polje ostaje prazno.
        if (session.Status == SessionStatus.Completed)
        {
            var window = await SessionCorrectionResolver.ResolveAsync(_db, userId, session.Id, cancellationToken);
            dto.Correction = window is null
                ? null
                : new SessionCorrectionDto
                {
                    CanCorrect = window.IsOpen,
                    Mode = window.Mode.ToString(),
                    BlockedBy = window.IsOpen ? null : window.BlockedBy.ToString(),
                    RevisionPending = session.RevisionPending
                };
        }

        return dto;
    }

    /// <summary>
    /// Predlog opterećenja za plan koji svoj cilj još nema upisan.
    ///
    /// Generator puni samo prvu nedelju; kasnije puni progresija, kada se isti dan
    /// prethodne nedelje završi. Do tada je <c>TargetWeightKg</c> prazan — pa je ekran
    /// pisao „Nema 1RM za ovu vežbu" i za vežbu čiji maksimum stoji zapisan. Isto se
    /// dešavalo i unutar jedne nedelje: sveža procena sa ponedeljka nije dolazila do
    /// četvrtka, jer se propis prenosi samo sa istog dana prethodne nedelje.
    ///
    /// Odgovor se računa pri čitanju, a ne upisuje: tako uvek polazi od najsvežijeg
    /// maksimuma, a u nedelje do kojih vežbač nije stigao se ne upisuju brojevi koje bi
    /// progresija ionako prepisala.
    ///
    /// Dva puta umesto toga govori poslednja upisana težina iste vežbe u ovom bloku, istim pravilom kojim se
    /// prenosi i posle završenog treninga (<see cref="NextWeekLoad"/>):
    ///
    /// - izolacija u opsegu preko 12 ponavljanja: njene serije većinom ne upisuju procenu, pa je maksimum na zapisu
    ///   stariji od onoga što je već digla;
    /// - težina koju je progresija upisala za trening koji je preskočen, ili u kome je vežba bila zamenjena samo za taj
    ///   put. Ona čeka, osim ako je vežbač u međuvremenu sam uneo maksimum ili test-seriju: tada važi nov podatak.
    ///
    /// Deload je 90% težine koju bi isti dan dobio kao trenažan, i kad je nedelja pre njega preskočena. Iz maksimuma i
    /// njegovog RIR-a bi u bloku održavanja, gde se RIR menja samo sa 3 na 4, ostala skoro puna težina.
    /// </summary>
    private async Task<Dictionary<Guid, EstimatedTarget>> ResolveEstimatedTargetsAsync(
        Guid userId,
        WorkoutSession session,
        IReadOnlyDictionary<Guid, decimal> bodyweightPortions,
        IReadOnlyDictionary<Guid, decimal> weightStepOverrides,
        CancellationToken cancellationToken)
    {
        // Samo za trening koji tek predstoji. Završen ili preskočen nosi istoriju: predlog
        // za nešto što se već desilo (ili neće) nije predlog nego šum — a i upit ispod bi se
        // plaćao pri svakom listanju istorije.
        if (!SessionLifecycle.IsPending(session.Status))
        {
            return [];
        }

        var missing = session.ExercisePlans
            .Where(plan => plan.TargetWeightKg is null && plan.Exercise.Type != ExerciseType.Timed)
            .ToList();

        // Vežba na vreme nema ni maksimum ni progresiju, ali ima težinu sa kojom je poslednji put držana.
        var estimates = await ResolveHeldLoadsAsync(userId, session, cancellationToken);

        if (missing.Count == 0)
        {
            return estimates;
        }

        var exerciseIds = missing.Select(plan => plan.ExerciseId).Distinct().ToList();

        var records = await _db.OneRepMaxRecords
            .AsNoTracking()
            .Where(record => record.UserId == userId && exerciseIds.Contains(record.ExerciseId))
            .Select(record => new
            {
                record.ExerciseId,
                ValueKg = record.PlanningKg ?? record.ValueKg,
                record.Source,
                record.RecordedAt,
                record.WorkoutSessionId
            })
            .ToListAsync(cancellationToken);

        // Isti izbor osnovne vrednosti koji koristi generator: najbolja u prozoru, ručni
        // unos poništava starije procene, prazan prozor pada na najnoviji zapis ikada.
        var now = DateTime.UtcNow;
        var oneRepMaxByExerciseId = records
            .GroupBy(record => record.ExerciseId)
            .Select(group => new
            {
                ExerciseId = group.Key,
                ValueKg = OneRepMaxBaseline.Select(
                    group
                        .Select(record => new OneRepMaxSample(record.ValueKg, record.Source, record.RecordedAt))
                        .ToList(),
                    now,
                    TrainingConstants.OneRepMaxLookbackDays,
                    allowStaleFallback: true)
            })
            .Where(entry => entry.ValueKg is not null)
            .ToDictionary(entry => entry.ExerciseId, entry => entry.ValueKg!.Value);

        var week = session.TrainingWeek;

        // Trenažne nedelje bloka do ove. Kad je vežba zamenjena samo za jedan trening, njena težina za taj trening čeka u
        // ReplacedTargetWeightKg.
        var earlierPlans = await _db.ExercisePlans
            .AsNoTracking()
            .Where(plan => exerciseIds.Contains(plan.ReplacedExerciseId ?? plan.ExerciseId)
                           && plan.WorkoutSessionId != session.Id
                           && plan.WorkoutSession.TrainingWeek.MesocycleId == week.MesocycleId
                           && plan.WorkoutSession.TrainingWeek.Mesocycle.UserId == userId
                           && plan.WorkoutSession.TrainingWeek.WeekNumber <= week.WeekNumber
                           && !plan.WorkoutSession.TrainingWeek.IsDeload)
            .Select(plan => new
            {
                ExerciseId = plan.ReplacedExerciseId ?? plan.ExerciseId,
                plan.WorkoutSession.DayLabel,
                plan.WorkoutSession.TrainingWeek.WeekNumber,
                TargetWeightKg = plan.ReplacedExerciseId == null ? plan.TargetWeightKg : plan.ReplacedTargetWeightKg,
                LiftedAt = plan.ReplacedExerciseId == null
                    ? plan.SetLogs.Max(set => (DateTime?)set.PerformedAt)
                    : null,
                Prescription = new LoadPrescription(
                    plan.RepRangeMin, plan.RepRangeMax, plan.TargetRir, plan.PrescribedSets)
            })
            .ToListAsync(cancellationToken);

        foreach (var plan in missing)
        {
            var oneRepMax = oneRepMaxByExerciseId.TryGetValue(plan.ExerciseId, out var value) ? value : (decimal?)null;
            var bodyweightLoadKg = BodyweightPortionResolver.PortionFor(bodyweightPortions, plan.ExerciseId);
            var weightStepKg = WeightStepResolver.Effective(weightStepOverrides, plan.ExerciseId, plan.Exercise.WeightStepKg);

            // Najkasnija nedelja, a u njoj isti dan pre drugog.
            var ofExercise = earlierPlans
                .Where(other => other.ExerciseId == plan.ExerciseId)
                .OrderByDescending(other => other.WeekNumber)
                .ThenByDescending(other => other.DayLabel == session.DayLabel)
                .ToList();

            // Maksimum koji je vežbač sam uneo posle poslednjeg podizanja ima prednost nad svakom težinom iz bloka. Samo ako
            // ga izbor maksimuma i uzima: test-serija koju je odložio kao nepotvrđenu ne menja ništa.
            var lastLiftedAt = ofExercise.Max(other => other.LiftedAt);
            var maximumIsNews = oneRepMax is not null
                                && records.Any(record => record.ExerciseId == plan.ExerciseId
                                                         && record.WorkoutSessionId is null
                                                         && record.ValueKg == oneRepMax
                                                         && record.RecordedAt > (lastLiftedAt ?? DateTime.MinValue));

            var trainingWeek = week.IsDeload
                ? ofExercise.FirstOrDefault(other => other.DayLabel == session.DayLabel)?.Prescription
                : null;

            if (TrainingLoad(trainingWeek ?? SessionLoadInputs.PrescriptionOf(plan)) is not { } load)
            {
                continue;
            }

            estimates[plan.Id] = trainingWeek is null
                ? load
                : load with { WeightKg = NextWeekLoad.DeloadLoad(load.WeightKg + bodyweightLoadKg, bodyweightLoadKg, weightStepKg) };

            EstimatedTarget? TrainingLoad(LoadPrescription prescription)
            {
                var fromMaximum = StartingLoad.FromOneRepMax(
                    _e1RmCalculator,
                    oneRepMax,
                    prescription,
                    bodyweightLoadKg,
                    weightStepKg);
                var rangeIsPastTheEstimate = prescription.RepRangeMax > TrainingConstants.EpleyRepCap;

                // Drugi dan iste vežbe se čita samo uz isti propis (benč na 3-5 ne govori o benču na 8-12), osim kad ničeg
                // drugog nema.
                var withLoad = ofExercise.Where(other => other.TargetWeightKg is not null).ToList();
                var earlier = withLoad.FirstOrDefault(other =>
                                  other.DayLabel == session.DayLabel || other.Prescription.Matches(prescription))
                              ?? withLoad.FirstOrDefault();

                // Prvu nedelju je upisao generator, iz maksimuma koji je tada važio; tek od druge težinu upisuje progresija.
                var waitsForItsWorkout = earlier is { LiftedAt: null, WeekNumber: > GeneratedTarget.StoredWeek };

                if (earlier is not null && !maximumIsNews && (waitsForItsWorkout || rangeIsPastTheEstimate))
                {
                    var carried = NextWeekLoad.For(
                        earlier.TargetWeightKg,
                        progressionWeightKg: null,
                        earlier.Prescription,
                        prescription,
                        nextIsDeload: false,
                        oneRepMax,
                        weightStepKg,
                        bodyweightLoadKg);

                    // Drugi propis i dalje može da da težinu iz maksimuma; tada ekran to i kaže.
                    if (carried is not null
                        && (carried != fromMaximum || rangeIsPastTheEstimate || prescription.Matches(earlier.Prescription)))
                    {
                        return new EstimatedTarget(carried.Value, FromMaximum: false);
                    }
                }

                return fromMaximum is null ? null : new EstimatedTarget(fromMaximum.Value, FromMaximum: true);
            }
        }

        return estimates;
    }

    /// <summary>
    /// The load an exercise done for time keeps when finishing a workout could not write it: the next week of the day
    /// was skipped, or had the exercise swapped for one workout. It is the load of the latest earlier week of the same
    /// day that has one, by the rule of <see cref="SessionOutcomes.HeldLoad"/> and without a step. What was held in a deload
    /// with no planned load is used only when no other week has a load.
    /// </summary>
    private async Task<Dictionary<Guid, EstimatedTarget>> ResolveHeldLoadsAsync(
        Guid userId,
        WorkoutSession session,
        CancellationToken cancellationToken)
    {
        var missing = session.ExercisePlans
            .Where(plan => plan.TargetWeightKg is null && plan.SecondsMin is not null)
            .ToList();
        if (missing.Count == 0)
        {
            return [];
        }

        var exerciseIds = missing.Select(plan => plan.ExerciseId).ToList();
        var week = session.TrainingWeek;
        var earlier = await _db.ExercisePlans
            .AsNoTracking()
            .Where(plan => exerciseIds.Contains(plan.ExerciseId)
                           && plan.SecondsMin != null
                           && plan.WorkoutSession.DayLabel == session.DayLabel
                           && plan.WorkoutSession.TrainingWeek.MesocycleId == week.MesocycleId
                           && plan.WorkoutSession.TrainingWeek.Mesocycle.UserId == userId
                           && plan.WorkoutSession.TrainingWeek.WeekNumber < week.WeekNumber)
            .Select(plan => new
            {
                plan.ExerciseId,
                plan.WorkoutSession.TrainingWeek.WeekNumber,
                plan.WorkoutSession.TrainingWeek.IsDeload,
                plan.TargetWeightKg,
                HeaviestKg = plan.SetLogs.Select(set => (decimal?)set.WeightKg).ToList()
            })
            .ToListAsync(cancellationToken);

        var loads = earlier
            .Select(plan => new
            {
                plan.ExerciseId,
                plan.WeekNumber,
                TrainingLoadKg = SessionOutcomes.HeldLoad(plan.TargetWeightKg, plan.HeaviestKg.Max(), plan.IsDeload),
                HeaviestKg = plan.HeaviestKg.Max()
            })
            .Where(plan => plan.TrainingLoadKg is not null || plan.HeaviestKg is not null)
            .OrderBy(plan => plan.TrainingLoadKg is null)
            .ThenByDescending(plan => plan.WeekNumber)
            .GroupBy(plan => plan.ExerciseId)
            .ToDictionary(group => group.Key, group => (group.First().TrainingLoadKg ?? group.First().HeaviestKg)!.Value);

        return missing
            .Where(plan => loads.ContainsKey(plan.ExerciseId))
            .ToDictionary(plan => plan.Id, plan => new EstimatedTarget(loads[plan.ExerciseId], FromMaximum: false));
    }

    /// <summary>
    /// The last performance as the card shows it. Targets per set come only from a session done at
    /// one load, inside today's range and up to the card's own rep target at that load, so the card
    /// never asks one set for more than it asks of the exercise, nor for fewer than the floor.
    /// </summary>
    private static LastPerformanceDto ToLastPerformance(ExercisePlanDto plan, IReadOnlyList<SetLog> lastSets, bool asksForMore)
    {
        var commonLoad = SetRepTargets.CommonLoad(lastSets.Select(set => set.WeightKg).ToList());
        List<int>? targets = null;
        if (commonLoad is not null && asksForMore && plan.SecondsMin is null)
        {
            var ceiling = StepAbsorption.RepsToEarnStep(
                commonLoad.Value,
                plan.BodyweightLoadKg,
                plan.WeightStepKg,
                plan.RepRangeMin,
                plan.RepRangeMax,
                plan.TargetRir);
            targets = SetRepTargets.ForSameLoad(
                lastSets.Select(set => new WorkingSet(set.Reps, set.Rir, set.IsFailure)).ToList(),
                plan.TargetSets,
                plan.RepRangeMin,
                plan.TargetRir,
                ceiling)?.ToList();
        }

        return new LastPerformanceDto
        {
            PerformedAt = lastSets.Max(set => set.PerformedAt),
            Sets = lastSets
                .Select(set => new LastSetDto
                {
                    WeightKg = set.WeightKg,
                    Reps = set.Reps,
                    Seconds = set.Seconds,
                    Rir = set.Rir,
                    IsFailure = set.IsFailure,
                    BodyweightLoadKg = set.BodyweightLoadKg,
                })
                .ToList(),
            CommonLoadKg = commonLoad,
            TargetReps = targets,
        };
    }

    /// <summary>A target computed on read, and whether it came from a maximum on file.</summary>
    private sealed record EstimatedTarget(decimal WeightKg, bool FromMaximum);

    private Task<IReadOnlyDictionary<Guid, decimal>> ResolvePortionsAsync(
        Guid userId,
        WorkoutSession session,
        CancellationToken cancellationToken)
    {
        return BodyweightPortionResolver.ResolveAsync(
            _db,
            userId,
            session.ExercisePlans.Select(plan => plan.ExerciseId).Distinct().ToList(),
            cancellationToken);
    }

    private IQueryable<WorkoutSession> BuildSessionDetailsQuery(Guid userId)
    {
        return _db.WorkoutSessions
            .AsNoTracking()
            .AsSplitQuery()
            .Include(workoutSession => workoutSession.TrainingWeek)
                .ThenInclude(week => week.Mesocycle)
            .Include(workoutSession => workoutSession.ExercisePlans)
                .ThenInclude(plan => plan.Exercise)
            .Include(workoutSession => workoutSession.ExercisePlans)
                .ThenInclude(plan => plan.SetLogs)
            .Include(workoutSession => workoutSession.ExercisePlans)
                .ThenInclude(plan => plan.ReplacedExercise)
            .Where(workoutSession => workoutSession.TrainingWeek.Mesocycle.UserId == userId);
    }

    private static WorkoutSessionDto ToDto(
        WorkoutSession session,
        IReadOnlyDictionary<Guid, decimal> weightStepOverrides,
        IReadOnlyDictionary<Guid, decimal> bodyweightPortions,
        IReadOnlyDictionary<Guid, EstimatedTarget> estimatedTargets,
        bool isLastTrainingWeek)
    {
        var mesocycle = session.TrainingWeek.Mesocycle;

        return new WorkoutSessionDto
        {
            Id = session.Id,
            WeekNumber = session.TrainingWeek.WeekNumber,
            IsDeload = session.TrainingWeek.IsDeload,
            IsAutoDeload = session.TrainingWeek.IsAutoDeload,
            // U deload nedelji se odmara, a u bloku održavanja se zadržava ono što je izgrađeno (pregled #182).
            AsksForMore = !session.TrainingWeek.IsDeload && mesocycle.Goal != Goal.Maintenance,
            DayLabel = session.DayLabel,
            Date = session.Date,
            Status = session.Status.ToString(),
            Note = session.Note,
            ExercisePlans = session.ExercisePlans
                .OrderBy(plan => plan.Order)
                .Select(plan => new ExercisePlanDto
                {
                    Id = plan.Id,
                    ExerciseId = plan.ExerciseId,
                    ExerciseName = plan.Exercise.Name,
                    ReplacedExerciseId = plan.ReplacedExerciseId,
                    ReplacedExerciseName = plan.ReplacedExercise?.Name,
                    Order = plan.Order,
                    TargetSets = plan.TargetSets,
                    PrescribedSets = plan.PrescribedSets,
                    RepRangeMin = plan.RepRangeMin,
                    RepRangeMax = plan.RepRangeMax,
                    SecondsMin = plan.SecondsMin,
                    SecondsMax = plan.SecondsMax,
                    TargetRir = plan.TargetRir,
                    TargetWeightKg = plan.TargetWeightKg
                                     ?? (estimatedTargets.TryGetValue(plan.Id, out var estimate)
                                         ? estimate.WeightKg
                                         : null),
                    // Razlika koju vežbač treba da vidi: cilj izveden iz maksimuma nije isto
                    // što i cilj koji je progresija izvela iz odrađenih serija.
                    TargetWeightIsEstimate = plan.TargetWeightKg is null
                                             && estimatedTargets.ContainsKey(plan.Id),
                    TargetWeightIsCarried = plan.TargetWeightKg is null
                                            && estimatedTargets.TryGetValue(plan.Id, out var carried)
                                            && !carried.FromMaximum,
                    WeightStepKg = WeightStepResolver.Effective(
                        weightStepOverrides,
                        plan.ExerciseId,
                        plan.Exercise.WeightStepKg),
                    Equipment = plan.Exercise.Equipment,
                    ExerciseType = plan.Exercise.Type.ToString(),
                    IsBodyweight = BodyweightPortionResolver.PortionFor(bodyweightPortions, plan.ExerciseId) > 0,
                    BodyweightLoadKg = BodyweightPortionResolver.PortionFor(bodyweightPortions, plan.ExerciseId),
                    IsCalibration = CalibrationSet.AppliesTo(
                        mesocycle.ExperienceLevel,
                        isLastTrainingWeek,
                        plan.Order,
                        plan.Exercise.Type,
                        plan.Exercise.SuitsLowReps,
                        plan.RepRangeMax,
                        plan.TargetRir,
                        mesocycle.Goal),
                    SetLogs = plan.SetLogs
                        .OrderBy(set => set.SetNumber)
                        .Select(SetLogMapper.ToDto)
                        .ToList()
                })
                .ToList()
        };
    }
}
