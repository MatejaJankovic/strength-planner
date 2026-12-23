using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.Analytics;

/// <summary>
/// Čita lične MEV/MAV/MRV granice i pomera ih posle svake završene nedelje.
/// Seed vrednosti iz <see cref="VolumeLandmark"/> ostaju referentna tačka: lične
/// granice su dozvoljene samo u pojasu oko njih i tu se vraćaju na reset.
/// </summary>
public sealed class VolumeLandmarkService
{
    private readonly AppDbContext _db;

    public VolumeLandmarkService(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Efektivne granice po mišićnoj grupi: lične ako postoje, inače seed vrednosti.
    ///
    /// Blok se traži jer seed vrednosti skalira nivo iskustva, a nivo pripada bloku, ne
    /// profilu koji se u međuvremenu mogao promeniti.
    /// </summary>
    public async Task<Dictionary<Guid, EffectiveLandmark>> GetEffectiveAsync(
        Guid userId,
        Guid mesocycleId,
        CancellationToken cancellationToken)
    {
        var seeds = await GetScaledSeedsAsync(userId, mesocycleId, cancellationToken);

        var personal = await _db.UserVolumeLandmarks
            .AsNoTracking()
            .Where(landmark => landmark.UserId == userId)
            .ToDictionaryAsync(landmark => landmark.MuscleGroupId, cancellationToken);

        return seeds.ToDictionary(
            entry => entry.Key,
            entry =>
            {
                var seed = entry.Value;

                if (personal.TryGetValue(entry.Key, out var own))
                {
                    return new EffectiveLandmark(
                        own.Mev,
                        own.Mav,
                        own.Mrv,
                        seed.Mev,
                        seed.Mav,
                        seed.Mrv,
                        IsPersonal: own.Mev != seed.Mev || own.Mav != seed.Mav || own.Mrv != seed.Mrv,
                        own.UpdatedAt);
                }

                return new EffectiveLandmark(
                    seed.Mev,
                    seed.Mav,
                    seed.Mrv,
                    seed.Mev,
                    seed.Mav,
                    seed.Mrv,
                    IsPersonal: false,
                    null);
            });
    }

    /// <summary>
    /// Pomera granice na osnovu svake nedelje mezociklusa koja je u celosti odrađena a
    /// još nije obračunata. Radi se nad celim mezociklusom, a ne samo nad nedeljom kojoj
    /// pripada upravo završena sesija, da nedelja koju je raniji obračun preskočio ne bi
    /// trajno propala. Pozivalac drži zaključavanje naloga (AccountTrainingLock), pa dva
    /// obračuna istog naloga ne teku uporedo. Deload nedelje se preskaču: namerno su
    /// submaksimalne, pa o toleranciji ne govore.
    ///
    /// Ništa ne upisuje: ocena umora, koja sledi, poredi nedelju sa upisanim granicama, dakle
    /// sa onima pod kojima je odrađena, a ne sa onima koje je ista nedelja upravo pomerila.
    /// </summary>
    public async Task AdaptPendingWeeksAsync(
        Guid userId,
        Guid mesocycleId,
        DateTime completedAt,
        CancellationToken cancellationToken)
    {
        var pendingWeekIds = await _db.TrainingWeeks
            .AsNoTracking()
            .Where(week => week.MesocycleId == mesocycleId
                           && week.Mesocycle.UserId == userId
                           && !week.IsDeload
                           && week.VolumeAdaptedAt == null
                           // Strože od „nedelja je gotova": traži se da je svaki trening
                           // zaista odrađen. Nedelja sa preskočenim danom je uradila manje
                           // nego što je propisala, a koliko volumena vežbaču treba ne može
                           // da se pročita iz nedelje koja se nije desila. Isto pravilo kao
                           // kod signala snage: ćutanje nije merenje.
                           && week.Sessions.All(session => session.Status == SessionStatus.Completed))
            .OrderBy(week => week.WeekNumber)
            .Select(week => week.Id)
            .ToListAsync(cancellationToken);

        foreach (var weekId in pendingWeekIds)
        {
            await AdaptWeekAsync(userId, mesocycleId, weekId, completedAt, cancellationToken);
        }
    }

    private async Task AdaptWeekAsync(
        Guid userId,
        Guid mesocycleId,
        Guid trainingWeekId,
        DateTime completedAt,
        CancellationToken cancellationToken)
    {
        // Uslovni UPDATE je i zaključavanje i provera: drugi zahtev koji je istovremeno
        // stigao dovde čeka na redu, pa vidi već upisan datum i dobija nula redova.
        var claimed = await _db.TrainingWeeks
            .Where(week => week.Id == trainingWeekId
                           && week.Mesocycle.UserId == userId
                           && week.VolumeAdaptedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(week => week.VolumeAdaptedAt, completedAt),
                cancellationToken);

        if (claimed == 0)
        {
            return;
        }

        // Blok održavanja ne uči granice: nedelja je namerno na MEV-u, pa o MAV-u i MRV-u ne
        // kaže ništa, a umor ili pad na minimalnom volumenu je skoro sigurno život, ne trening
        // (VolumeAdaptation, Goal.Maintenance). Nedelja je ipak obračunata (datum je upisan), da
        // se ne bi stalno vraćala među neobračunate.
        var goal = await _db.Mesocycles
            .AsNoTracking()
            .Where(mesocycle => mesocycle.Id == mesocycleId && mesocycle.UserId == userId)
            .Select(mesocycle => (Goal?)mesocycle.Goal)
            .FirstOrDefaultAsync(cancellationToken);

        if (!GoalPrescriptions.LearnsVolumeLimits(goal))
        {
            return;
        }

        var responses = await GetWeeklyResponsesAsync(userId, trainingWeekId, cancellationToken);
        if (responses.Count == 0)
        {
            return;
        }

        // Dokaz o stimulusu, po mišiću. Traži se samo na putanji učenja granica — ostali
        // pozivaoci odgovora (balansiranje, udeo prema MRV-u) ga ne čitaju, pa ne plaćaju
        // ni upite.
        var strengthByMuscleGroupId = await GetStrengthChangeAsync(
            userId,
            trainingWeekId,
            cancellationToken);

        // Isto čitanje nedelju ranije: granice se po snazi sude iz proseka dva uzastopna
        // čitanja, jer je jedno pretežno šum (VolumeAdaptation.TwoWeekChangeThreshold).
        var previousWeekId = await ComparableWeek.PreviousTrainingWeekIdAsync(
            _db,
            userId,
            trainingWeekId,
            cancellationToken);
        var previousStrengthByMuscleGroupId = previousWeekId is null
            ? new Dictionary<Guid, decimal>()
            : await GetStrengthChangeAsync(userId, previousWeekId.Value, cancellationToken);

        var seeds = await GetScaledSeedsAsync(userId, mesocycleId, cancellationToken);

        var personal = await _db.UserVolumeLandmarks
            .Where(landmark => landmark.UserId == userId)
            .ToDictionaryAsync(landmark => landmark.MuscleGroupId, cancellationToken);

        // Red koji je ranija nedelja iz istog obračuna tek dodala još nije u bazi, pa ga upit ne
        // vraća. Bez njega bi ova dodala drugi za isti mišić, a jedinstveni indeks bi oborio ceo
        // završetak treninga - i svaki sledeći pokušaj.
        foreach (var added in _db.UserVolumeLandmarks.Local.Where(landmark => landmark.UserId == userId))
        {
            personal.TryAdd(added.MuscleGroupId, added);
        }

        foreach (var (muscleGroupId, response) in responses)
        {
            if (!seeds.TryGetValue(muscleGroupId, out var seed))
            {
                continue;
            }

            var measured = response with
            {
                StrengthChangeShare = strengthByMuscleGroupId.TryGetValue(muscleGroupId, out var change)
                    ? change
                    : null,
                PreviousStrengthChangeShare = previousStrengthByMuscleGroupId.TryGetValue(muscleGroupId, out var previous)
                    ? previous
                    : null
            };

            personal.TryGetValue(muscleGroupId, out var row);
            var current = row is null
                ? seed
                : new VolumeLandmarkValues(row.Mev, row.Mav, row.Mrv);

            var adjusted = VolumeAdaptation.Adjust(current, seed, measured);
            if (adjusted == current)
            {
                continue;
            }

            // Šta je ova nedelja pomerila, da bi se ispravkom treninga iz nje moglo vratiti
            // (UndoWeekAsync). Beleži se ono što se stvarno desilo, posle svih ograničenja.
            var shift = LandmarkShift.Between(current, adjusted);
            _db.VolumeLandmarkChanges.Add(new VolumeLandmarkChange
            {
                Id = Guid.NewGuid(),
                TrainingWeekId = trainingWeekId,
                MuscleGroupId = muscleGroupId,
                MevDelta = shift.Mev,
                MavDelta = shift.Mav,
                MrvDelta = shift.Mrv
            });

            if (row is null)
            {
                _db.UserVolumeLandmarks.Add(new UserVolumeLandmark
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    MuscleGroupId = muscleGroupId,
                    Mev = adjusted.Mev,
                    Mav = adjusted.Mav,
                    Mrv = adjusted.Mrv,
                    UpdatedAt = completedAt
                });
            }
            else
            {
                row.Mev = adjusted.Mev;
                row.Mav = adjusted.Mav;
                row.Mrv = adjusted.Mrv;
                row.UpdatedAt = completedAt;
            }
        }
    }

    /// <summary>
    /// Uzima nazad ono što je jedna već obračunata nedelja uradila granicama, i vraća je među
    /// neobračunate, da se ponovo obračuna iz ispravljenih serija.
    ///
    /// Pomeraj nedelje je zapisan kad je obračunata (<see cref="VolumeLandmarkChange"/>);
    /// granice same pamte samo trenutne vrednosti. Nedelje obračunate posle nje su se
    /// oslanjale na granice koje su već sadržale njen pomeraj, pa ovo nije tačan inverz u
    /// svakom slučaju, ali je rezultat uvek pojas koji pravila dozvoljavaju
    /// (<see cref="VolumeAdaptation.Undo"/>). Promene ostaju u change trackeru; pozivalac ih
    /// upisuje pre nego što nedelju ponovo obračuna.
    /// </summary>
    public async Task UndoWeekAsync(
        Guid userId,
        Guid mesocycleId,
        Guid trainingWeekId,
        CancellationToken cancellationToken)
    {
        await _db.TrainingWeeks
            .Where(week => week.Id == trainingWeekId && week.Mesocycle.UserId == userId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(week => week.VolumeAdaptedAt, (DateTime?)null),
                cancellationToken);

        var changes = await _db.VolumeLandmarkChanges
            .Where(change => change.TrainingWeekId == trainingWeekId
                             && change.TrainingWeek.Mesocycle.UserId == userId)
            .ToListAsync(cancellationToken);

        if (changes.Count == 0)
        {
            return;
        }

        var seeds = await GetScaledSeedsAsync(userId, mesocycleId, cancellationToken);
        var personal = await _db.UserVolumeLandmarks
            .Where(landmark => landmark.UserId == userId)
            .ToDictionaryAsync(landmark => landmark.MuscleGroupId, cancellationToken);

        foreach (var change in changes)
        {
            if (!personal.TryGetValue(change.MuscleGroupId, out var row)
                || !seeds.TryGetValue(change.MuscleGroupId, out var seed))
            {
                continue;
            }

            var undone = VolumeAdaptation.Undo(
                new VolumeLandmarkValues(row.Mev, row.Mav, row.Mrv),
                seed,
                new LandmarkShift(change.MevDelta, change.MavDelta, change.MrvDelta));

            if (undone == seed)
            {
                // Granice su se vratile na seed: red koji bi ih samo ponavljao ne treba, i ne
                // sme da ih predstavlja kao lične.
                _db.UserVolumeLandmarks.Remove(row);
                continue;
            }

            row.Mev = undone.Mev;
            row.Mav = undone.Mav;
            row.Mrv = undone.Mrv;
        }

        _db.VolumeLandmarkChanges.RemoveRange(changes);
    }

    /// <summary>
    /// Populacione granice skalirane nivoom iskustva korisnika.
    ///
    /// Serija početnika je slabiji stimulus i njegov oporavak je nerazvijen, pa mu ceo
    /// pojas stoji niže; napredan vežbač podnosi i traži više. Adaptacija onda kreće od
    /// te tačke, a ne od populacionog proseka — i reset se vraća na nju.
    /// </summary>
    private async Task<Dictionary<Guid, VolumeLandmarkValues>> GetScaledSeedsAsync(
        Guid userId,
        Guid mesocycleId,
        CancellationToken cancellationToken)
    {
        var level = await BlockExperienceLevel.ForBlockAsync(_db, userId, mesocycleId, cancellationToken);

        var seeds = await _db.VolumeLandmarks
            .AsNoTracking()
            .Select(landmark => new { landmark.MuscleGroupId, landmark.Mev, landmark.Mav, landmark.Mrv })
            .ToListAsync(cancellationToken);

        return seeds.ToDictionary(
            seed => seed.MuscleGroupId,
            seed => ExperienceProgramming.ScaleLandmarks(
                new VolumeLandmarkValues(seed.Mev, seed.Mav, seed.Mrv),
                level));
    }

    /// <summary>
    /// Vraća lične granice na seed vrednosti (briše redove). Promene ostaju u change
    /// trackeru — pozivalac ih upisuje.
    /// </summary>
    public async Task ResetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var rows = await _db.UserVolumeLandmarks
            .Where(landmark => landmark.UserId == userId)
            .ToListAsync(cancellationToken);

        _db.UserVolumeLandmarks.RemoveRange(rows);

        // Pomeraji nedelja se odnose na granice koje više ne postoje: vraćanje bi ih
        // oduzimalo od seed vrednosti.
        var changes = await _db.VolumeLandmarkChanges
            .Where(change => change.TrainingWeek.Mesocycle.UserId == userId)
            .ToListAsync(cancellationToken);
        _db.VolumeLandmarkChanges.RemoveRange(changes);
    }

    /// <summary>
    /// Koliko se promenila snaga po mišićnoj grupi u odnosu na poslednju uporedivu nedelju.
    ///
    /// Poređenje je domensko pravilo (<see cref="StrengthChange"/>): ista vežba, isti broj
    /// efektivnih ponavljanja - a za seriju preko 12 ponavljanja, koja procenu ne daje, ista
    /// težina. Mišiću se pripisuju sve vežbe koje ga opterećuju, i primarno i
    /// sekundarno, sa istim težinom — doprinos meri koliko je vežba nosila <i>volumena</i> za
    /// taj mišić, a ovde se pita nešto drugo: da li je ono što mišić diže poraslo. Mišić koji
    /// je ograničavajući faktor u sekundarnoj ulozi o tome govori jednako.
    ///
    /// Prazno kada nema uporedive nedelje: prva nedelja bloka, ili nedelja čija se
    /// ponavljanja ne poklapaju sa prethodnom. Granice tada stoje.
    /// </summary>
    private async Task<Dictionary<Guid, decimal>> GetStrengthChangeAsync(
        Guid userId,
        Guid trainingWeekId,
        CancellationToken cancellationToken)
    {
        var week = await _db.TrainingWeeks
            .AsNoTracking()
            .Where(candidate => candidate.Id == trainingWeekId && candidate.Mesocycle.UserId == userId)
            .Select(candidate => new { candidate.MesocycleId, candidate.WeekNumber })
            .FirstOrDefaultAsync(cancellationToken);

        if (week is null)
        {
            return [];
        }

        var previousWeekNumber = await ComparableWeek.PreviousTrainingWeekAsync(
            _db,
            userId,
            week.MesocycleId,
            week.WeekNumber,
            cancellationToken);

        if (previousWeekNumber is null)
        {
            return [];
        }

        // Kalibraciona serija nije uporediva sa serijama prethodne nedelje: njoj se rezerva ne
        // procenjuje, a njima jeste (CalibrationSets).
        var calibration = await CalibrationSets.IdsAsync(_db, userId, week.MesocycleId, cancellationToken);

        // Spoj sa mišićima je join, a ne SelectMany preko navigacije: to drugo SQLite ne ume da prevede
        // (APPLY), pa nijedna nedelja sa prethodnom nije mogla da se zatvori u testu nad bazom. Značenje
        // je isto, a prvi test koji je to pokušao bila je ocena umora nedelje sa odgovorima vežbača.
        var samples = await _db.SetLogs
            .AsNoTracking()
            .Where(set => set.ExercisePlan.WorkoutSession.TrainingWeek.MesocycleId == week.MesocycleId
                          && set.ExercisePlan.WorkoutSession.TrainingWeek.Mesocycle.UserId == userId
                          && set.ExercisePlan.Exercise.Type != ExerciseType.Timed
                          && (set.ExercisePlan.WorkoutSession.TrainingWeek.WeekNumber == week.WeekNumber
                              || set.ExercisePlan.WorkoutSession.TrainingWeek.WeekNumber == previousWeekNumber))
            .Join(
                _db.ExerciseMuscles,
                set => set.ExercisePlan.ExerciseId,
                muscle => muscle.ExerciseId,
                (set, muscle) => new
                {
                    muscle.MuscleGroupId,
                    SetId = set.Id,
                    IsCurrent = set.ExercisePlan.WorkoutSession.TrainingWeek.WeekNumber == week.WeekNumber,
                    set.ExercisePlan.ExerciseId,
                    set.Reps,
                    set.Rir,
                    TotalLoadKg = set.WeightKg + set.BodyweightLoadKg
                })
            .ToListAsync(cancellationToken);

        var changes = new Dictionary<Guid, decimal>();

        foreach (var group in samples.Where(sample => !calibration.Contains(sample.SetId)).GroupBy(sample => sample.MuscleGroupId))
        {
            var change = StrengthChange.ChangeShare(
                group.Where(sample => sample.IsCurrent)
                    .Select(sample => new StrengthSample(sample.ExerciseId, sample.Reps, sample.Rir, sample.TotalLoadKg)),
                group.Where(sample => !sample.IsCurrent)
                    .Select(sample => new StrengthSample(sample.ExerciseId, sample.Reps, sample.Rir, sample.TotalLoadKg)));

            if (change is not null)
            {
                changes[group.Key] = change.Value;
            }
        }

        return changes;
    }

    /// <summary>
    /// Sažima nedelju u jedan odgovor po mišićnoj grupi. Sve se meri doprinosom serije
    /// (primarna 1.0, sekundarna 0.5) pomnoženim stimulativnim udelom, pa ni sekundarni
    /// rad ni serija daleko od otkaza ne broje kao pun.
    /// </summary>
    public async Task<Dictionary<Guid, VolumeResponse>> GetWeeklyResponsesAsync(
        Guid userId,
        Guid trainingWeekId,
        CancellationToken cancellationToken)
    {
        // Spoj sa mišićima je join, a ne SelectMany preko navigacije: to drugo SQLite ne ume
        // da prevede (APPLY), pa ovaj upit nije mogao da uđe u test nad bazom.
        var contributions = await _db.SetLogs
            .AsNoTracking()
            .Where(set => set.ExercisePlan.WorkoutSession.TrainingWeekId == trainingWeekId
                          && set.ExercisePlan.WorkoutSession.TrainingWeek.Mesocycle.UserId == userId)
            .Join(
                _db.ExerciseMuscles,
                set => set.ExercisePlan.ExerciseId,
                muscle => muscle.ExerciseId,
                (set, muscle) => new SetContribution(
                    muscle.MuscleGroupId,
                    muscle.Contribution,
                    set.Reps,
                    set.Rir,
                    set.IsFailure,
                    set.ExercisePlan.TargetRir,
                    set.ExercisePlan.RepRangeMin,
                    set.Id,
                    set.ExercisePlan.Exercise.Type == ExerciseType.Timed))
            .ToListAsync(cancellationToken);

        var calibration = await CalibrationSetsOfWeekAsync(userId, trainingWeekId, cancellationToken);

        return contributions
            .GroupBy(item => item.MuscleGroupId)
            .ToDictionary(
                group => group.Key,
                group =>
                {
                    var measured = group
                        .Select(item => new
                        {
                            item.Contribution,
                            item.IsFailure,
                            Set = new WorkingSet(item.Reps, item.Rir, item.IsFailure),
                            item.TargetRir,
                            item.RepRangeMin,
                            item.IsTimed,
                            IsCalibration = calibration.Contains(item.SetId)
                        })
                        .Select(item => new
                        {
                            item.Contribution,
                            item.IsFailure,
                            item.Set,
                            Credit = StimulativeVolume.CreditFor(item.Set),
                            item.TargetRir,
                            item.RepRangeMin,
                            item.IsTimed,
                            item.IsCalibration
                        })
                        .ToList();

                    // Zamor pravi svaka odrađena serija, pa se on meri sirovim zbirom.
                    var rawWeight = measured.Sum(item => item.Contribution);

                    // Izdržaj je serija kao i svaka druga (nosi RIR 0, pa mu je i stimulativni udeo pun), ali
                    // o težini ne kaže ništa: nema ni rezervu ni otkaz. Zato ulazi u oba zbira, a ne i u
                    // odstupanje RIR-a ni u udeo otkaza - ni kao imenilac, jer bi ga razblažio.
                    var holdWeight = measured.Where(item => item.IsTimed).Sum(item => item.Contribution);
                    var weightInReps = rawWeight - holdWeight;

                    // Stimulus pravi samo serija blizu otkaza — to je mera koju granice uče.
                    var stimulativeWeight = measured.Sum(item => item.Contribution * item.Credit);

                    // Udeo otkaza je pitanje o zamoru, pa deli sirovim zbirom. Sa
                    // stimulativnim imeniocem bi nedelja od deset laganih i dve otkazane
                    // serije prijavila udeo 1.0 umesto 0.17, pa bi pragovi umora
                    // (0.25 / 0.125) izgubili kalibraciju i MEV bi se survao na svoj pod.
                    //
                    // Kalibraciona serija je otkaz koji je plan propisao, a ne znak da je nedelja
                    // bila preteška, pa ulazi u zbir, ali ne i u otkaze.
                    var failed = measured
                        .Where(item => item.IsFailure && !item.IsCalibration && !item.IsTimed)
                        .Sum(item => item.Contribution);
                    var failureShare = weightInReps == 0 ? 0m : failed / weightInReps;

                    if (stimulativeWeight == 0)
                    {
                        // Nedelja bez ijedne stimulativne serije ne govori ništa o tome
                        // koliko volumena korisnik podnosi. Odstupanje RIR-a se namerno
                        // ne prijavljuje: sve te serije nose veliko pozitivno odstupanje
                        // ("prelako"), ali to je posao progresije da ispravi opterećenjem,
                        // a ne granica volumena da protumači kao toleranciju.
                        return new VolumeResponse(0, rawWeight, 0, failureShare, HoldSets: holdWeight);
                    }

                    // Odstupanje RIR-a se računa istom domenskom funkcijom koju koristi
                    // ocena umora: samo nad dovršenim serijama, ponderisano doprinosom
                    // mišiću i blizinom otkaza. Ovde je ranije stajala druga računica — nad
                    // SVIM serijama — pa je jedan otkaz obarao i prosek i udeo otkaza, a
                    // uslov "imao je rezerve" je I-uslov nad ta dva. Jedan događaj je
                    // zatvarao obe polovine.
                    var deviation = FatigueEvaluator.AverageRirDeviation(measured.Where(item => !item.IsTimed).Select(item =>
                        new RirSample(
                            item.Set,
                            item.RepRangeMin,
                            item.TargetRir,
                            item.Contribution * item.Credit)));

                    return new VolumeResponse(
                        stimulativeWeight,
                        rawWeight,
                        deviation,
                        failureShare,
                        HoldSets: holdWeight);
                });
    }

    /// <summary>Kalibracione serije bloka kome nedelja pripada (<see cref="CalibrationSets"/>).</summary>
    private async Task<HashSet<Guid>> CalibrationSetsOfWeekAsync(
        Guid userId,
        Guid trainingWeekId,
        CancellationToken cancellationToken)
    {
        var mesocycleId = await _db.TrainingWeeks
            .AsNoTracking()
            .Where(trainingWeek => trainingWeek.Id == trainingWeekId && trainingWeek.Mesocycle.UserId == userId)
            .Select(trainingWeek => (Guid?)trainingWeek.MesocycleId)
            .SingleOrDefaultAsync(cancellationToken);

        return mesocycleId is null
            ? []
            : await CalibrationSets.IdsAsync(_db, userId, mesocycleId.Value, cancellationToken);
    }

    private sealed record SetContribution(
        Guid MuscleGroupId,
        decimal Contribution,
        int Reps,
        int Rir,
        bool IsFailure,
        int TargetRir,
        int RepRangeMin,
        Guid SetId,
        bool IsTimed);
}

/// <summary>Granice koje važe za korisnika, uz seed vrednosti radi poređenja u UI-ju.</summary>
public sealed record EffectiveLandmark(
    int Mev,
    int Mav,
    int Mrv,
    int SeedMev,
    int SeedMav,
    int SeedMrv,
    bool IsPersonal,
    DateTime? UpdatedAt);
