using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.DTOs.Sessions;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Mesocycles;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.TrainingLogs;

/// <summary>
/// Zamena vežbe za ostatak bloka (A2): vežba se menja u svakom treningu istog dana koji još
/// čeka, od izabranog treninga do kraja bloka. Ili samo za jedan trening (izveštaj o testiranju:
/// sprava je danas zauzeta): tada mesto u danu i dalje pripada vežbi bloka
/// (<see cref="Domain.Entities.ExercisePlan.ReplacedExerciseId"/>), ostali treninzi i deload je
/// zadržavaju, a izbor vežbe bloka među zamenama poništava zamenu.
///
/// Menja se samo vežba. Opseg, RIR i serije ostaju propis bloka za to mesto, pa je zamena
/// dozvoljena samo vežbi kojoj bi blok propisao isto (<see cref="ExerciseSubstitution"/>).
/// Opterećenje se briše: računa se pri čitanju iz maksimuma nove vežbe, kao za svaku vežbu
/// koja još nema odrađen trening, a posle prvog odrađenog dana ga vodi progresija. Prošlost se
/// ne dira: trening koji je počeo ili ima upisanu seriju ostaje sa vežbom koju je radio.
/// </summary>
public sealed class ExerciseSubstitutionService : IExerciseSubstitutionService
{
    private readonly AppDbContext _db;
    private readonly WeeklySetPlanner _setPlanner;

    public ExerciseSubstitutionService(AppDbContext db, WeeklySetPlanner setPlanner)
    {
        _db = db;
        _setPlanner = setPlanner;
    }

    public async Task<IReadOnlyList<ExerciseAlternativeDto>> GetAlternativesAsync(
        Guid userId,
        Guid exercisePlanId,
        CancellationToken cancellationToken = default)
    {
        var plan = await LoadReplaceablePlanAsync(userId, exercisePlanId, cancellationToken);
        var exercises = await LoadExercisesAsync(userId, cancellationToken);

        return Alternatives(plan, exercises)
            .OrderBy(exercise => exercise.Name)
            .Select(exercise => new ExerciseAlternativeDto
            {
                ExerciseId = exercise.Profile.ExerciseId,
                Name = exercise.Name,
                Equipment = exercise.Equipment,
                IsCustom = exercise.IsCustom
            })
            .ToList();
    }

    public async Task<Guid> SubstituteAsync(
        Guid userId,
        Guid exercisePlanId,
        Guid exerciseId,
        bool thisSessionOnly = false,
        CancellationToken cancellationToken = default)
    {
        // Zamena i balansiranje idu zajedno ili nikako: blok sa zamenjenom vežbom a bez
        // prebalansiranih nedelja bi nosio volumen stare vežbe. U transakciji je i provera da na
        // vežbi nema serije, pa serija upisana u međuvremenu ne završi na novoj vežbi.
        await using var transaction = _db.Database.CurrentTransaction is null
            ? await _db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        await AccountTrainingLock.AcquireAsync(_db, userId, cancellationToken);

        var plan = await LoadReplaceablePlanAsync(userId, exercisePlanId, cancellationToken);
        var exercises = await LoadExercisesAsync(userId, cancellationToken);

        if (!Alternatives(plan, exercises).Any(exercise => exercise.Profile.ExerciseId == exerciseId))
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Validation,
                "Ova vežba ne može da zameni planiranu: mora da radi isti mišić, da bude istog tipa i da je blok propisuje isto.");
        }

        // Zamena samo za ovaj trening ide dok trening traje (sprava je zauzeta sada). Planiran trening
        // prepisuju progresija, deload i nov maksimum, a svi traže plan po vežbi, pa bi zamena u njemu
        // ostala sa zastarelom težinom vežbe bloka ili poslala progresiju u pogrešnu nedelju (pregled #185).
        // Zato zamena samo za ovaj trening postoji samo u treningu koji je počeo, a poništava se kad se
        // trening vrati na plan (OneSessionSwaps).
        if (thisSessionOnly && exerciseId != plan.SlotExerciseId && plan.Status != SessionStatus.InProgress)
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Conflict,
                "Vežba se menja samo za ovaj trening dok trening traje.");
        }

        // Vraćanje vežbe bloka je uvek samo ovaj trening: ostali je i onako imaju.
        var onlyThisSession = thisSessionOnly || exerciseId == plan.SlotExerciseId;
        if (onlyThisSession)
        {
            var only = await _db.ExercisePlans.SingleAsync(other => other.Id == plan.PlanId, cancellationToken);
            if (exerciseId == plan.SlotExerciseId)
            {
                // Vraćanje vežbe bloka poništava zamenu, sa težinom koju je imala.
                only.ExerciseId = exerciseId;
                only.TargetWeightKg = only.ReplacedTargetWeightKg;
                only.ReplacedExerciseId = null;
                only.ReplacedTargetWeightKg = null;
            }
            else
            {
                // Prva zamena pamti vežbu bloka i njenu težinu; druga zamena istog dana ih ne dira.
                if (only.ReplacedExerciseId is null)
                {
                    only.ReplacedExerciseId = only.ExerciseId;
                    only.ReplacedTargetWeightKg = only.TargetWeightKg;
                }

                only.ExerciseId = exerciseId;
                only.TargetWeightKg = null;
            }
        }
        else
        {
            // Isti dan bloka od ovog treninga do kraja, u treninzima koji još čekaju. Ovaj plan je
            // uključen i kad je njegov trening započet, ako na njemu još nema serije. Mesto se traži
            // po vežbi bloka, pa zamena iz treninga u kome je vežba već zamenjena samo za taj dan
            // stiže i do ostalih treninga. Planirani treninzi zamenu samo za jedan trening nemaju.
            var targets = await _db.ExercisePlans
                .Include(other => other.WorkoutSession)
                    .ThenInclude(session => session.ExercisePlans)
                .Where(other => other.WorkoutSession.TrainingWeek.MesocycleId == plan.MesocycleId
                                && other.WorkoutSession.TrainingWeek.Mesocycle.UserId == userId
                                && other.WorkoutSession.DayLabel == plan.DayLabel
                                && other.WorkoutSession.TrainingWeek.WeekNumber >= plan.WeekNumber
                                && (other.Id == plan.PlanId
                                    || (other.ExerciseId == plan.SlotExerciseId
                                        && other.WorkoutSession.Status == SessionStatus.Planned))
                                && !other.SetLogs.Any())
                .ToListAsync(cancellationToken);

            foreach (var target in targets)
            {
                // Trening koji novu vežbu već ima ne dobija je dvaput.
                if (target.Id != plan.PlanId
                    && target.WorkoutSession.ExercisePlans.Any(other => other.ExerciseId == exerciseId))
                {
                    continue;
                }

                target.ExerciseId = exerciseId;
                target.TargetWeightKg = null;

                // Složena vežba donosi svoju granicu serija (mrtvo dizanje), i odnosi je kad ode. Važi i za propis, i kad je
                // broj otkucan u ličnom šablonu: otkucan je za vežbu koja odlazi. Izolacijama je granica ista, pa se ne dira.
                if (exercises[exerciseId].Profile.Type == ExerciseType.Compound)
                {
                    target.MaxSets = GoalPrescriptions.MaxSetsPerWorkout(
                        plan.Goal,
                        ExerciseType.Compound,
                        exercises[exerciseId].MaxSets,
                        target.BaseRepRangeMax);
                    target.PrescribedSets = Math.Min(target.PrescribedSets, target.MaxSets ?? target.PrescribedSets);
                    target.TargetSets = Math.Min(target.TargetSets, target.MaxSets ?? target.TargetSets);
                }

                target.ReplacedExerciseId = null;
                target.ReplacedTargetWeightKg = null;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);

        // Drugi mišić sekundarno (na primer veslanje sa šipkom i na sajli rade biceps isto, ali
        // ne svaka zamena) menja nedelju, pa se ona ponovo balansira - osim kad je vežbač
        // izabrao da serije prate njegov šablon. Zamena samo za ovaj trening nedelju ne menja: trening
        // u toku ne ulazi u raspodelu (WeeklySetPlanner gleda planirane treninge i odrađene serije), a
        // propis nedelje se čita po vežbi bloka.
        if (!onlyThisSession && plan.SetAllocation == SetAllocation.TargetVolume)
        {
            await _setPlanner.RebalanceAsync(userId, plan.MesocycleId, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
        }

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return plan.SessionId;
    }

    /// <summary>
    /// Vežbe koje mogu da stoje na ovom mestu. Pravilo se pita za vežbu bloka, ne za današnju zamenu:
    /// mesto je njeno. Zato je, dok je vežba zamenjena samo za danas, ponuđena i vežba bloka (to je
    /// povratak), a ne nudi se ono što trening već ima, uključujući današnju zamenu.
    /// </summary>
    private static IEnumerable<ExerciseOption> Alternatives(
        ReplaceablePlan plan,
        IReadOnlyDictionary<Guid, ExerciseOption> exercises)
    {
        if (!exercises.TryGetValue(plan.SlotExerciseId, out var slot))
        {
            return [];
        }

        return exercises.Values.Where(candidate =>
            (candidate.Profile.ExerciseId == plan.SlotExerciseId
             && plan.SlotExerciseId != plan.ExerciseId
             && !plan.SessionExerciseIds.Contains(plan.SlotExerciseId))
            // Vraćanje vežbe bloka gore ne gleda arhivu: ona je i dalje vežba tog mesta.
            || (!candidate.IsArchived
                && ExerciseSubstitution.CanReplace(slot.Profile, candidate.Profile)
                && !plan.SessionExerciseIds.Contains(candidate.Profile.ExerciseId)));
    }

    private async Task<ReplaceablePlan> LoadReplaceablePlanAsync(
        Guid userId,
        Guid exercisePlanId,
        CancellationToken cancellationToken)
    {
        var plan = await _db.ExercisePlans
            .AsNoTracking()
            .Where(candidate => candidate.Id == exercisePlanId
                                && candidate.WorkoutSession.TrainingWeek.Mesocycle.UserId == userId)
            .Select(candidate => new
            {
                candidate.Id,
                candidate.ExerciseId,
                candidate.ReplacedExerciseId,
                candidate.WorkoutSessionId,
                candidate.WorkoutSession.DayLabel,
                candidate.WorkoutSession.Status,
                candidate.WorkoutSession.TrainingWeek.WeekNumber,
                candidate.WorkoutSession.TrainingWeek.MesocycleId,
                candidate.WorkoutSession.TrainingWeek.Mesocycle.SetAllocation,
                candidate.WorkoutSession.TrainingWeek.Mesocycle.Goal,
                HasSets = candidate.SetLogs.Any()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (plan is null)
        {
            throw new TrainingLogException(TrainingLogErrorType.NotFound, "Exercise plan was not found.");
        }

        // Zamena gleda unapred. Završen ili preskočen trening je istorija, a vežba na kojoj je
        // serija već upisana se radi.
        if (plan.HasSets || plan.Status is not (SessionStatus.Planned or SessionStatus.InProgress))
        {
            throw new TrainingLogException(
                TrainingLogErrorType.Conflict,
                "Vežba se menja samo u treningu koji još čeka i dok na njoj nema upisane serije.");
        }

        // Vežbe treninga, i vežbe bloka koje su na drugim mestima danas zamenjene: vraćaju se tamo, pa ne
        // smeju da uđu na ovo mesto, inače bi povratak dao istu vežbu dvaput (pregled #185). Vežba bloka
        // ovog mesta nije tu: ona je povratak ovog mesta.
        var sessionPlans = await _db.ExercisePlans
            .AsNoTracking()
            .Where(other => other.WorkoutSessionId == plan.WorkoutSessionId)
            .Select(other => new { other.Id, other.ExerciseId, other.ReplacedExerciseId })
            .ToListAsync(cancellationToken);
        var sessionExerciseIds = sessionPlans
            .Select(other => other.ExerciseId)
            .Concat(sessionPlans
                .Where(other => other.Id != plan.Id && other.ReplacedExerciseId is not null)
                .Select(other => other.ReplacedExerciseId!.Value))
            .ToList();

        return new ReplaceablePlan(
            plan.Id,
            plan.ExerciseId,
            plan.ReplacedExerciseId ?? plan.ExerciseId,
            plan.WorkoutSessionId,
            plan.DayLabel,
            plan.WeekNumber,
            plan.MesocycleId,
            plan.SetAllocation,
            plan.Goal,
            plan.Status,
            sessionExerciseIds.ToHashSet());
    }

    /// <summary>Sistemske vežbe i vežbe ovog korisnika, sa onim što pravilo zamene čita.</summary>
    private async Task<IReadOnlyDictionary<Guid, ExerciseOption>> LoadExercisesAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var exercises = await _db.Exercises
            .AsNoTracking()
            .Where(exercise => !exercise.IsCustom || exercise.CreatedByUserId == userId)
            .Select(exercise => new
            {
                exercise.Id,
                exercise.Name,
                exercise.Equipment,
                exercise.IsCustom,
                exercise.IsArchived,
                exercise.Type,
                exercise.SuitsLowReps,
                exercise.BodyweightShare,
                exercise.MaxSets
            })
            .ToListAsync(cancellationToken);

        // Udeli se čitaju u memoriji: poređenje decimalnog udela u upitu SQLite poredi kao tekst.
        var muscles = await _db.ExerciseMuscles
            .AsNoTracking()
            .Select(link => new { link.ExerciseId, link.MuscleGroupId, link.Contribution })
            .ToListAsync(cancellationToken);
        var primariesByExerciseId = muscles
            .Where(link => link.Contribution == 1.0m)
            .GroupBy(link => link.ExerciseId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyCollection<Guid>)group.Select(link => link.MuscleGroupId).ToList());

        return exercises.ToDictionary(
            exercise => exercise.Id,
            exercise => new ExerciseOption(
                new SubstitutionProfile(
                    exercise.Id,
                    exercise.Type,
                    exercise.SuitsLowReps,
                    primariesByExerciseId.TryGetValue(exercise.Id, out var primaries) ? primaries : [],
                    IsLoadable: !(string.Equals(exercise.Equipment, "Bodyweight", StringComparison.OrdinalIgnoreCase)
                                  && exercise.BodyweightShare == 0m)),
                exercise.Name,
                exercise.Equipment,
                exercise.IsCustom,
                exercise.IsArchived,
                exercise.MaxSets));
    }

    /// <param name="SlotExerciseId">
    /// Vežba bloka na ovom mestu: ona koju je današnja zamena zamenila, ili sama vežba plana.
    /// </param>
    private sealed record ReplaceablePlan(
        Guid PlanId,
        Guid ExerciseId,
        Guid SlotExerciseId,
        Guid SessionId,
        string DayLabel,
        int WeekNumber,
        Guid MesocycleId,
        SetAllocation SetAllocation,
        Goal Goal,
        SessionStatus Status,
        IReadOnlySet<Guid> SessionExerciseIds);

    private sealed record ExerciseOption(
        SubstitutionProfile Profile,
        string Name,
        string Equipment,
        bool IsCustom,
        bool IsArchived,
        int? MaxSets);
}
