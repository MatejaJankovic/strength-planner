using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.DTOs.Sessions;
using StrengthPlanner.Application.DTOs.SetLogs;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Analytics;
using StrengthPlanner.Infrastructure.Mesocycles;
using StrengthPlanner.Infrastructure.Persistence;
using StrengthPlanner.Infrastructure.TrainingLogs;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// Završetak treninga je jedna transakcija sa više koraka - procena maksimuma i progresija,
/// zatvaranje nedelje (granice volumena i ocena umora), balansiranje i prelazak na sledeći
/// blok - i do sada nijedan test nije pozvao <c>SessionService.CompleteAsync</c>. Ovi testovi
/// beleže šta ta metoda danas radi, da bi se delila na korake (#117) bez promene ponašanja i
/// da bi isti koraci mogli da posluže ispravci završenog treninga.
/// </summary>
public class SessionCompletionTests
{
    /// <summary>
    /// Tri serije 100 kg x 12 uz RIR 1 u opsegu 8-12: vrh opsega, pa težina ide gore. Druga
    /// vežba nema nijednu seriju, pa u narednu nedelju prenosi planiranih 80 kg.
    /// </summary>
    [Fact]
    public async Task Completing_WritesTheEstimate_AndTheNextWeeksTarget()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);

        var result = await CompleteAsync(database, seed.WeekOneSession);

        Assert.Equal(SessionStatus.Completed.ToString(), result.Status);

        var squat = result.Exercises.Single(summary => summary.ExerciseId == seed.Squat);
        Assert.Equal(100m, squat.UsedWeightKg);
        Assert.NotNull(squat.E1Rm);
        // Procena je iznad ručno upisanih 130 kg, pa je ovo rekord; druga vežba nema procenu.
        Assert.True(squat.IsPr);
        Assert.True(squat.WeightIncreased);
        Assert.Equal(102.5m, squat.NextWeightKg);
        Assert.Equal(2.5m, squat.WeightChangeKg);

        var untouched = result.Exercises.Single(summary => summary.ExerciseId == seed.Hack);
        Assert.Null(untouched.E1Rm);
        Assert.False(untouched.IsPr);
        Assert.Equal(80m, untouched.UsedWeightKg);
        Assert.Equal(80m, untouched.NextWeightKg);

        await using var read = database.NewContext();
        var nextWeek = await read.ExercisePlans
            .Where(plan => plan.WorkoutSessionId == seed.WeekTwoSession)
            .ToDictionaryAsync(plan => plan.ExerciseId, plan => plan.TargetWeightKg);
        Assert.Equal(102.5m, nextWeek[seed.Squat]);
        Assert.Equal(80m, nextWeek[seed.Hack]);

        // Procena se upisuje kao zasebna, računata vrednost - uz ručni unos od 130 kg.
        var estimates = await read.OneRepMaxRecords
            .Where(record => record.ExerciseId == seed.Squat && record.Source == OneRepMaxSource.Estimated)
            .ToListAsync();
        Assert.Single(estimates);
        Assert.Equal(squat.E1Rm, estimates[0].ValueKg);
    }

    /// <summary>
    /// G2: 100 kg x 12 uz RIR 1 čita 143.333 kg, a zapis ima dve decimale. Ista serija od prošle
    /// nedelje, sačuvana kao 143.33, mora da ostane rekord koji se ne obara sam od sebe, a nova
    /// procena mora da se upiše sa istom preciznošću sa kojom se poredi. Test sklop drži decimalu
    /// tačno (SQLite), pa ovo proverava upisanu vrednost, a ne samo poređenje.
    /// </summary>
    [Fact]
    public async Task Completing_TheSameSetAsLastWeek_IsNotARecord_AndStoresTheEstimateAtRecordPrecision()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);
        await using (var db = database.NewContext())
        {
            db.OneRepMaxRecords.Add(new OneRepMaxRecord
            {
                Id = Guid.NewGuid(),
                UserId = database.UserId,
                ExerciseId = seed.Squat,
                ValueKg = 143.33m,
                Source = OneRepMaxSource.Estimated,
                RecordedAt = DateTime.UtcNow.AddDays(-7)
            });
            await db.SaveChangesAsync();
        }

        var result = await CompleteAsync(database, seed.WeekOneSession);

        var squat = result.Exercises.Single(summary => summary.ExerciseId == seed.Squat);
        Assert.Equal(143.33m, squat.E1Rm);
        Assert.False(squat.IsPr);

        await using var read = database.NewContext();
        var newest = await read.OneRepMaxRecords
            .Where(record => record.ExerciseId == seed.Squat && record.WorkoutSessionId == seed.WeekOneSession)
            .SingleAsync();
        Assert.Equal(143.33m, newest.ValueKg);
    }

    /// <summary>G3: trening započet greškom, bez ijedne serije, vraća se na plan.</summary>
    [Fact]
    public async Task CancellingAStart_WithNothingLogged_PutsTheWorkoutBackOnThePlan()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);
        await RemoveSetsAsync(database, seed.WeekOneSession);

        await using (var context = database.NewContext())
        {
            var session = await NewService(context).CancelStartAsync(database.UserId, seed.WeekOneSession);
            Assert.Equal(SessionStatus.Planned.ToString(), session.Status);
        }

        await using var read = database.NewContext();
        Assert.Equal(
            SessionStatus.Planned,
            (await read.WorkoutSessions.SingleAsync(candidate => candidate.Id == seed.WeekOneSession)).Status);
    }

    /// <summary>
    /// Zamena samo za ovaj trening postoji samo u treningu koji je počeo. Kad se trening vrati na plan,
    /// vežba bloka se vraća sa svojom težinom (pregled #185): planiran trening prepisuju progresija, deload
    /// i nov maksimum, a svi traže plan po vežbi.
    /// </summary>
    [Fact]
    public async Task CancellingAStart_UndoesAOneSessionSwap()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);
        await RemoveSetsAsync(database, seed.WeekOneSession);
        var legPress = await SwapSquatForTodayAsync(database, seed.WeekOneSession, seed.Squat);

        await using (var context = database.NewContext())
        {
            await NewService(context).CancelStartAsync(database.UserId, seed.WeekOneSession);
        }

        await AssertSquatIsBackAsync(database, seed.WeekOneSession, seed.Squat, legPress);
    }

    /// <summary>Isto važi kad se na plan vrati trening završen bez serije, pa zabeležen kao preskočen.</summary>
    [Fact]
    public async Task PuttingASkippedWorkoutBackOnThePlan_UndoesAOneSessionSwap()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);
        await RemoveSetsAsync(database, seed.WeekOneSession);
        var legPress = await SwapSquatForTodayAsync(database, seed.WeekOneSession, seed.Squat);
        await CompleteAsync(database, seed.WeekOneSession);

        await using (var context = database.NewContext())
        {
            var session = await NewService(context).UnskipAsync(database.UserId, seed.WeekOneSession);
            Assert.Equal(SessionStatus.Planned.ToString(), session.Status);
        }

        await AssertSquatIsBackAsync(database, seed.WeekOneSession, seed.Squat, legPress);
    }

    private static async Task<Guid> SwapSquatForTodayAsync(SqliteDatabase database, Guid sessionId, Guid squatId)
    {
        var legPress = database.AddExercise("Leg Press", equipment: "Machine");
        await using var db = database.NewContext();
        var squat = await db.ExercisePlans.SingleAsync(plan => plan.WorkoutSessionId == sessionId && plan.ExerciseId == squatId);
        squat.ReplacedExerciseId = squatId;
        squat.ReplacedTargetWeightKg = squat.TargetWeightKg;
        squat.ExerciseId = legPress;
        squat.TargetWeightKg = null;
        await db.SaveChangesAsync();
        return legPress;
    }

    private static async Task AssertSquatIsBackAsync(SqliteDatabase database, Guid sessionId, Guid squatId, Guid legPress)
    {
        await using var read = database.NewContext();
        var plans = await read.ExercisePlans.Where(plan => plan.WorkoutSessionId == sessionId).ToListAsync();
        var squat = Assert.Single(plans, plan => plan.ExerciseId == squatId);
        Assert.Equal(100m, squat.TargetWeightKg);
        Assert.Null(squat.ReplacedExerciseId);
        Assert.Null(squat.ReplacedTargetWeightKg);
        Assert.DoesNotContain(plans, plan => plan.ExerciseId == legPress);
    }

    /// <summary>Sa upisanom serijom početak nije greška nego trening, pa se ne vraća na plan.</summary>
    [Fact]
    public async Task CancellingAStart_WithALoggedSet_IsRefused_AndChangesNothing()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);

        await using (var context = database.NewContext())
        {
            var error = await Assert.ThrowsAsync<StrengthPlanner.Application.Exceptions.TrainingLogException>(
                () => NewService(context).CancelStartAsync(database.UserId, seed.WeekOneSession));
            Assert.Equal(StrengthPlanner.Application.Exceptions.TrainingLogErrorType.Conflict, error.ErrorType);
        }

        await using var read = database.NewContext();
        Assert.Equal(
            SessionStatus.InProgress,
            (await read.WorkoutSessions.SingleAsync(candidate => candidate.Id == seed.WeekOneSession)).Status);
    }

    /// <summary>
    /// G3: „Završi trening“ bez ijedne serije je prolazio i trening se brojao kao odrađen. Sada se
    /// beleži kao preskočen: bez procene maksimuma, bez progresije, i nedelja ne uči granice volumena.
    /// </summary>
    [Fact]
    public async Task FinishingWithoutASet_SettlesTheWorkoutAsSkipped()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);
        await RemoveSetsAsync(database, seed.WeekOneSession);

        var result = await CompleteAsync(database, seed.WeekOneSession);

        Assert.Equal(SessionStatus.Skipped.ToString(), result.Status);
        Assert.Empty(result.Exercises);

        await using var read = database.NewContext();
        var session = await read.WorkoutSessions.SingleAsync(candidate => candidate.Id == seed.WeekOneSession);
        Assert.Equal(SessionStatus.Skipped, session.Status);
        Assert.Null(session.CompletedAt);
        Assert.False(await read.OneRepMaxRecords.AnyAsync(record => record.WorkoutSessionId == seed.WeekOneSession));
        // Pregled #177: „nema zapisa o promeni granica“ prolazi i za prazan završetak koji se broji kao
        // odrađen, jer prazna nedelja ništa ne pomera. Nedelja koja je učila ima upisano vreme učenja.
        Assert.Null((await read.TrainingWeeks.SingleAsync(week => week.Id == seed.WeekOne)).VolumeAdaptedAt);
    }

    /// <summary>
    /// Pregled #177: posle „Otkaži početak“ server ne sme da primi seriju u trening vraćen na plan, ni
    /// sa ovog uređaja ni kasnije iz reda drugog.
    /// </summary>
    [Fact]
    public async Task APlannedWorkout_DoesNotTakeSets()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);
        Guid planId;
        await using (var db = database.NewContext())
        {
            planId = await db.ExercisePlans
                .Where(plan => plan.WorkoutSessionId == seed.WeekTwoSession && plan.ExerciseId == seed.Squat)
                .Select(plan => plan.Id)
                .SingleAsync();
        }

        await using var context = database.NewContext();
        var error = await Assert.ThrowsAsync<StrengthPlanner.Application.Exceptions.TrainingLogException>(
            () => new SetLogService(context).AddSetAsync(
                database.UserId,
                planId,
                new() { WeightKg = 100m, Reps = 10, Rir = 1 }));
        Assert.Equal(StrengthPlanner.Application.Exceptions.TrainingLogErrorType.Conflict, error.ErrorType);
    }

    private static async Task RemoveSetsAsync(SqliteDatabase database, Guid sessionId)
    {
        await using var db = database.NewContext();
        db.SetLogs.RemoveRange(db.SetLogs.Where(set => set.ExercisePlan.WorkoutSessionId == sessionId));
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Nedelja je zatvorena kad je poslednji trening nedelje završen: tada dobija ocenu umora i
    /// obračun granica volumena, oba tačno jednom.
    /// </summary>
    [Fact]
    public async Task Completing_TheLastSessionOfAWeek_ClosesTheWeek()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);

        await CompleteAsync(database, seed.WeekOneSession);

        await using var read = database.NewContext();
        var week = await read.TrainingWeeks.SingleAsync(candidate => candidate.Id == seed.WeekOne);
        Assert.NotNull(week.FatigueScore);
        Assert.NotNull(week.VolumeAdaptedAt);

        var untouchedWeek = await read.TrainingWeeks.SingleAsync(candidate => candidate.Id == seed.WeekTwo);
        Assert.Null(untouchedWeek.FatigueScore);
        Assert.Null(untouchedWeek.VolumeAdaptedAt);
    }

    /// <summary>
    /// Dve odrađene a neobračunate nedelje obračunavaju se istim završetkom. Prva pravi lični red
    /// granica, a druga mora da ga nađe i nastavi od njega: dok ga nije videla, dodavala je drugi
    /// red za isti mišić, jedinstveni indeks ga je odbijao i trening nije mogao da se završi ni iz
    /// kog pokušaja.
    /// </summary>
    [Fact]
    public async Task Completing_WithAnEarlierWeekNotYetCounted_CountsBothWeeks_OneAfterTheOther()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);
        await PrepareAnUncountedHardWeekBeforeTheOneInProgressAsync(database, seed);

        var result = await CompleteAsync(database, seed.WeekTwoSession);

        Assert.Equal(SessionStatus.Completed.ToString(), result.Status);
        await AssertBothWeeksCountedAsync(database, seed);
    }

    /// <summary>
    /// Ista dva obračuna idu i kroz ispravku završenog treninga: ona uzima nazad svoju nedelju, pa
    /// obračunava sve neobračunate.
    /// </summary>
    [Fact]
    public async Task Correcting_WithAnEarlierWeekNotYetCounted_CountsBothWeeks_OneAfterTheOther()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);
        await PrepareAnUncountedHardWeekBeforeTheOneInProgressAsync(database, seed);
        await CompleteAsync(database, seed.WeekTwoSession);

        await using (var db = database.NewContext())
        {
            db.VolumeLandmarkChanges.RemoveRange(await db.VolumeLandmarkChanges.ToListAsync());
            db.UserVolumeLandmarks.RemoveRange(await db.UserVolumeLandmarks.ToListAsync());
            foreach (var week in await db.TrainingWeeks.ToListAsync())
            {
                week.VolumeAdaptedAt = null;
            }

            await db.SaveChangesAsync();
        }

        await using (var context = database.NewContext())
        {
            await NewRevisionService(context).ReviseAsync(database.UserId, seed.WeekTwoSession, CancellationToken.None);
        }

        await AssertBothWeeksCountedAsync(database, seed);
    }

    /// <summary>
    /// Ocena umora poredi nedelju sa granicama pod kojima je odrađena. Ista nedelja ovde spušta
    /// MRV sa 20 na 19; da ocena čita već spušten, 19 serija bi bilo ceo MRV i naredna nedelja bi
    /// postala deload zbog toga što je ova jednom već uračunata. Isto važi za ispravku bez izmena.
    /// </summary>
    [Fact]
    public async Task ClosingAWeek_ScoresItAgainstTheLimitsItWasTrainedUnder()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);

        await using (var db = database.NewContext())
        {
            var squatPlan = await db.ExercisePlans
                .Include(plan => plan.SetLogs)
                .SingleAsync(plan => plan.WorkoutSessionId == seed.WeekOneSession && plan.ExerciseId == seed.Squat);
            db.SetLogs.RemoveRange(squatPlan.SetLogs);

            // Devetnaest serija na MRV-u od 20, četiri do otkaza: naporno, ali ispod praga deload-a.
            for (var number = 1; number <= 19; number++)
            {
                db.SetLogs.Add(new SetLog
                {
                    Id = Guid.NewGuid(),
                    ExercisePlanId = squatPlan.Id,
                    SetNumber = number,
                    WeightKg = 100m,
                    Reps = 10,
                    Rir = 0,
                    IsFailure = number <= 4,
                    PerformedAt = DateTime.UtcNow
                });
            }

            await db.SaveChangesAsync();
        }

        await CompleteAsync(database, seed.WeekOneSession);
        await AssertScoredAgainstTwentyAsync(database, seed);

        await using (var context = database.NewContext())
        {
            await NewRevisionService(context).ReviseAsync(database.UserId, seed.WeekOneSession, CancellationToken.None);
        }

        await AssertScoredAgainstTwentyAsync(database, seed);
    }

    private static async Task AssertScoredAgainstTwentyAsync(SqliteDatabase database, Seed seed)
    {
        await using var read = database.NewContext();
        Assert.Equal(19, Assert.Single(await read.UserVolumeLandmarks.ToListAsync()).Mrv);

        var scored = await read.TrainingWeeks.SingleAsync(week => week.Id == seed.WeekOne);
        // Sa MRV-om 20 ocena je 0,568; sa 19 bi bila 0,605, preko praga od 0,60.
        Assert.InRange(scored.FatigueScore!.Value, 0.55m, 0.59m);

        var next = await read.TrainingWeeks.SingleAsync(week => week.Id == seed.WeekTwo);
        Assert.False(next.IsDeload);
    }

    private static SessionRevisionService NewRevisionService(AppDbContext context)
    {
        var landmarks = new VolumeLandmarkService(context);
        return new SessionRevisionService(
            context,
            landmarks,
            new DeloadService(context, landmarks),
            new WeeklySetPlanner(context, landmarks, new WeeklyVolumeTargetResolver(context)));
    }

    /// <summary>
    /// Prva nedelja je odrađena, a obračun ju je preskočio; trening druge je u toku. Obe nose po
    /// dvadeset serija do otkaza ispod opsega, što je znak da je gornja granica previsoka.
    /// </summary>
    private static async Task PrepareAnUncountedHardWeekBeforeTheOneInProgressAsync(
        SqliteDatabase database,
        Seed seed)
    {
        await using var db = database.NewContext();
        var sessions = await db.WorkoutSessions
            .Include(session => session.ExercisePlans)
            .Where(session => session.Id == seed.WeekOneSession || session.Id == seed.WeekTwoSession)
            .ToDictionaryAsync(session => session.Id);

        sessions[seed.WeekOneSession].Status = SessionStatus.Completed;
        sessions[seed.WeekTwoSession].Status = SessionStatus.InProgress;

        foreach (var session in sessions.Values)
        {
            var squatPlan = session.ExercisePlans.Single(plan => plan.ExerciseId == seed.Squat);
            for (var number = 4; number <= 23; number++)
            {
                db.SetLogs.Add(new SetLog
                {
                    Id = Guid.NewGuid(),
                    ExercisePlanId = squatPlan.Id,
                    SetNumber = number,
                    WeightKg = 100m,
                    Reps = 5,
                    Rir = 0,
                    IsFailure = true,
                    PerformedAt = DateTime.UtcNow
                });
            }
        }

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Seed je MRV 20; svaka nedelja ga spušta za jedan, druga od onoga što je prva ostavila.
    /// </summary>
    private static async Task AssertBothWeeksCountedAsync(SqliteDatabase database, Seed seed)
    {
        await using var read = database.NewContext();
        Assert.Equal(18, Assert.Single(await read.UserVolumeLandmarks.ToListAsync()).Mrv);

        var changes = await read.VolumeLandmarkChanges.ToListAsync();
        Assert.Equal(
            [(seed.WeekOne, -1), (seed.WeekTwo, -1)],
            changes
                .OrderBy(change => change.TrainingWeekId == seed.WeekOne ? 0 : 1)
                .Select(change => (change.TrainingWeekId, change.MrvDelta)));

        var counted = await read.TrainingWeeks
            .Where(week => week.Id == seed.WeekOne || week.Id == seed.WeekTwo)
            .ToListAsync();
        Assert.All(counted, week => Assert.NotNull(week.VolumeAdaptedAt));
    }

    /// <summary>
    /// Završen trening se ne završava drugi put: obračun (procena, progresija, granice) bi se
    /// ponovio, a zapisi udvostručili.
    /// </summary>
    [Fact]
    public async Task Completing_ACompletedSession_Conflicts_AndWritesNothing()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);
        await CompleteAsync(database, seed.WeekOneSession);

        var error = await Assert.ThrowsAsync<StrengthPlanner.Application.Exceptions.TrainingLogException>(
            () => CompleteAsync(database, seed.WeekOneSession));

        Assert.Equal(StrengthPlanner.Application.Exceptions.TrainingLogErrorType.Conflict, error.ErrorType);
        await using var read = database.NewContext();
        Assert.Equal(
            1,
            await read.OneRepMaxRecords.CountAsync(record => record.Source == OneRepMaxSource.Estimated));
    }

    /// <summary>
    /// Završava se samo trening koji traje. Planiran nije počeo (završetak bez serija bi iz ničega upisao posledice
    /// nedelje), a preskočen je odgovor vežbača, koji se ne pretvara u završen trening mimo ekrana. Ekran nijedno ne
    /// nudi; do sada ih je izravan poziv API-ja prihvatao oba, jer je provera bila samo „nije završen".
    /// </summary>
    [Theory]
    [InlineData(SessionStatus.Planned)]
    [InlineData(SessionStatus.Skipped)]
    public async Task Completing_ASessionThatIsNotInProgress_Conflicts_AndWritesNothing(SessionStatus status)
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);

        await using (var db = database.NewContext())
        {
            var session = await db.WorkoutSessions.SingleAsync(candidate => candidate.Id == seed.WeekOneSession);
            session.Status = status;
            await db.SaveChangesAsync();
        }

        var error = await Assert.ThrowsAsync<StrengthPlanner.Application.Exceptions.TrainingLogException>(
            () => CompleteAsync(database, seed.WeekOneSession));

        Assert.Equal(StrengthPlanner.Application.Exceptions.TrainingLogErrorType.Conflict, error.ErrorType);
        await using var read = database.NewContext();
        Assert.Equal(status, (await read.WorkoutSessions.SingleAsync(candidate => candidate.Id == seed.WeekOneSession)).Status);
        Assert.Equal(0, await read.OneRepMaxRecords.CountAsync(record => record.Source == OneRepMaxSource.Estimated));
        Assert.Null((await read.TrainingWeeks.SingleAsync(week => week.Id == seed.WeekOne)).FatigueScore);
    }

    /// <summary>
    /// Trening iz drugog naloga se ne vidi: obračun je ograničen po korisniku.
    /// </summary>
    [Fact]
    public async Task Completing_AnotherUsersSession_IsNotFound()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);

        await using var context = database.NewContext();
        var service = NewService(context);

        var error = await Assert.ThrowsAsync<StrengthPlanner.Application.Exceptions.TrainingLogException>(
            () => service.CompleteAsync(Guid.NewGuid(), seed.WeekOneSession, null, CancellationToken.None));

        Assert.Equal(StrengthPlanner.Application.Exceptions.TrainingLogErrorType.NotFound, error.ErrorType);
    }

    /// <summary>
    /// Sa balansiranjem ka nedeljnom cilju trening koji se završava prolazi i kroz
    /// <c>RebalanceAsync</c>: preostali dan iste nedelje propisuje deset serija za mišić koji je
    /// već na tri, pa mu se serije skidaju i rezime to prijavljuje.
    /// </summary>
    [Fact]
    public async Task Completing_WithTargetVolume_CutsTheRestOfTheWeekToTheTarget()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.TargetVolume, secondDayInWeekOne: true);

        var result = await CompleteAsync(database, seed.WeekOneSession);

        var change = Assert.Single(result.VolumeAdjustments);
        Assert.Equal("Day B", change.DayLabel);
        Assert.Equal(10, change.FromSets);
        // Cilj nedelje je MAV od 12 serija, a tri su već odrađene: ostaje devet.
        Assert.Equal(9, change.ToSets);

        await using var read = database.NewContext();
        var dayB = await read.ExercisePlans.SingleAsync(plan => plan.WorkoutSession.DayLabel == "Day B");
        Assert.Equal(change.ToSets, dayB.TargetSets);
        Assert.Equal(10, dayB.PrescribedSets);
    }

    /// <summary>
    /// Blok koji prati šablon doslovno se ne balansira ni pri završetku treninga: izbor važi i
    /// posle prvog treninga, ne samo do njega.
    /// </summary>
    [Fact]
    public async Task Completing_WhileFollowingTheTemplate_LeavesTheRestOfTheWeekAlone()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate, secondDayInWeekOne: true);

        var result = await CompleteAsync(database, seed.WeekOneSession);

        Assert.Empty(result.VolumeAdjustments);
        await using var read = database.NewContext();
        var dayB = await read.ExercisePlans.SingleAsync(plan => plan.WorkoutSession.DayLabel == "Day B");
        Assert.Equal(10, dayB.TargetSets);
    }

    /// <summary>
    /// Izdvojeni korak sam: naredni planovi su istog dana u kasnijim nedeljama i samo za vežbe
    /// ovog treninga. Drugi dan iste nedelje i vežba koje u treningu nema ne ulaze.
    /// </summary>
    [Fact]
    public async Task TheNextPlans_AreTheSameDayLaterWeeks_ForTheExercisesOfTheSession()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);
        var other = database.AddExercise("Leg Press", equipment: "Machine");

        await using (var db = database.NewContext())
        {
            var weekTwo = await db.TrainingWeeks.SingleAsync(week => week.Id == seed.WeekTwo);
            var dayB = new WorkoutSession { Id = Guid.NewGuid(), DayLabel = "Day B", Status = SessionStatus.Planned, TrainingWeekId = weekTwo.Id };
            dayB.ExercisePlans.Add(Plan(seed.Squat, order: 1, weightKg: 100m));
            db.WorkoutSessions.Add(dayB);

            var dayA = await db.WorkoutSessions.SingleAsync(session => session.Id == seed.WeekTwoSession);
            var extra = Plan(other, order: 3, weightKg: 150m);
            extra.WorkoutSessionId = dayA.Id;
            db.ExercisePlans.Add(extra);
            await db.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        var session = await LoadSessionAsync(context, seed.WeekOneSession);

        var nextPlans = await new SessionOutcomes(context)
            .LoadNextPlansAsync(database.UserId, session, CancellationToken.None);

        Assert.Equal(
            [seed.Squat, seed.Hack],
            nextPlans.Select(plan => plan.ExerciseId));
        Assert.All(nextPlans, plan => Assert.Equal(seed.WeekTwoSession, plan.WorkoutSessionId));
    }

    /// <summary>
    /// Izdvojeni korak sam: već završen trening naredne nedelje se ne dira (završetak van
    /// redosleda ne sme da prepiše odrađene ciljeve), a tuđi nalog ne vidi ništa.
    /// </summary>
    [Fact]
    public async Task TheNextPlans_NeverIncludeACompletedSession_OrAnotherUsersPlans()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);

        await using (var db = database.NewContext())
        {
            var weekTwoSession = await db.WorkoutSessions.SingleAsync(session => session.Id == seed.WeekTwoSession);
            weekTwoSession.Status = SessionStatus.Completed;
            await db.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        var session = await LoadSessionAsync(context, seed.WeekOneSession);
        var outcomes = new SessionOutcomes(context);

        Assert.Empty(await outcomes.LoadNextPlansAsync(database.UserId, session, CancellationToken.None));

        await using (var db = database.NewContext())
        {
            var weekTwoSession = await db.WorkoutSessions.SingleAsync(candidate => candidate.Id == seed.WeekTwoSession);
            weekTwoSession.Status = SessionStatus.Planned;
            await db.SaveChangesAsync();
        }

        await using var fresh = database.NewContext();
        var stranger = await new SessionOutcomes(fresh)
            .LoadNextPlansAsync(Guid.NewGuid(), await LoadSessionAsync(fresh, seed.WeekOneSession), CancellationToken.None);
        Assert.Empty(stranger);
    }

    /// <summary>
    /// Zamena samo za ovaj trening: sledeća nedelja ima vežbu bloka, pa je završetak ne dira. Težina zamenske
    /// vežbe ne prelazi na vežbu bloka, a vežba bloka sledeće nedelje zadržava svoj cilj, kao posle
    /// preskočenog treninga.
    /// </summary>
    [Fact]
    public async Task Completing_AOneDaySwap_LeavesTheBlockExerciseOfNextWeekAlone()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);
        var legPress = database.AddExercise("Leg Press", equipment: "Machine");

        await using (var db = database.NewContext())
        {
            var squat = await db.ExercisePlans.SingleAsync(plan =>
                plan.WorkoutSessionId == seed.WeekOneSession && plan.ExerciseId == seed.Squat);
            squat.ReplacedExerciseId = seed.Squat;
            squat.ReplacedTargetWeightKg = squat.TargetWeightKg;
            squat.ExerciseId = legPress;
            squat.TargetWeightKg = null;
            await db.SaveChangesAsync();
        }

        var result = await CompleteAsync(database, seed.WeekOneSession);
        Assert.Contains(result.Exercises, summary => summary.ExerciseId == legPress);

        await using var read = database.NewContext();
        var nextWeek = await read.ExercisePlans
            .Where(plan => plan.WorkoutSessionId == seed.WeekTwoSession)
            .ToDictionaryAsync(plan => plan.ExerciseId, plan => plan.TargetWeightKg);
        Assert.Equal(100m, nextWeek[seed.Squat]);
        Assert.False(nextWeek.ContainsKey(legPress));
    }

    private static Task<WorkoutSession> LoadSessionAsync(AppDbContext context, Guid sessionId)
    {
        return context.WorkoutSessions
            .Include(workoutSession => workoutSession.TrainingWeek)
                .ThenInclude(week => week.Mesocycle)
            .Include(workoutSession => workoutSession.ExercisePlans)
                .ThenInclude(plan => plan.Exercise)
            .Include(workoutSession => workoutSession.ExercisePlans)
                .ThenInclude(plan => plan.SetLogs)
            .SingleAsync(workoutSession => workoutSession.Id == sessionId);
    }

    /// <summary>
    /// Izdvojeni korak sam: upisuje cilj naredne nedelje i procenu, a rezime tek posle
    /// <c>Settle</c> čita ono što je zaista upisano - ne ono što je progresija predložila.
    /// </summary>
    [Fact]
    public async Task TheSummary_ReadsTheStoredTarget_OnlyAfterSettle()
    {
        using var database = new SqliteDatabase();
        var seed = await SeedAsync(database, SetAllocation.FollowTemplate);

        await using var context = database.NewContext();
        var session = await LoadSessionAsync(context, seed.WeekOneSession);
        var outcomes = new SessionOutcomes(context);
        var nextPlans = await outcomes.LoadNextPlansAsync(database.UserId, session, CancellationToken.None);

        var outcome = await outcomes.ApplyAsync(
            database.UserId,
            session,
            nextPlans,
            DateTime.UtcNow,
            CancellationToken.None);

        var squat = outcome.Summaries.Single(summary => summary.ExerciseId == seed.Squat);
        Assert.Null(squat.NextWeightKg);

        // Deload ili balansiranje bi sada mogli da prepišu cilj na istom entitetu.
        nextPlans.Single(plan => plan.ExerciseId == seed.Squat).TargetWeightKg = 90m;
        outcome.Settle();

        Assert.Equal(90m, squat.NextWeightKg);
        Assert.Equal(-10m, squat.WeightChangeKg);
        Assert.False(squat.WeightIncreased);
    }

    private static async Task<CompleteSessionResultDto> CompleteAsync(SqliteDatabase database, Guid sessionId)
    {
        await using var context = database.NewContext();
        return await NewService(context).CompleteAsync(database.UserId, sessionId, null, CancellationToken.None);
    }

    internal static SessionService NewService(AppDbContext context)
    {
        var landmarks = new VolumeLandmarkService(context);
        return new SessionService(
            context,
            landmarks,
            new DeloadService(context, landmarks),
            new WeeklySetPlanner(context, landmarks, new WeeklyVolumeTargetResolver(context)),
            // Mezociklus ovde nije u bloku, pa pomoćni servis plana nikad ne dolazi do generatora.
            new MacrocycleService(context, null!, null!));
    }

    private sealed record Seed(
        Guid Squat,
        Guid Hack,
        Guid WeekOne,
        Guid WeekTwo,
        Guid WeekOneSession,
        Guid WeekTwoSession);

    /// <summary>
    /// Blok hipertrofije od četiri nedelje, jedan trening ("Day A") nedeljno. U prvoj nedelji
    /// trening je u toku, u drugoj planiran. Čučanj ima tri odrađene serije, druga vežba nijednu.
    /// </summary>
    private static async Task<Seed> SeedAsync(
        SqliteDatabase database,
        SetAllocation allocation,
        bool secondDayInWeekOne = false)
    {
        var quads = Guid.NewGuid();
        var squat = Guid.NewGuid();
        var hack = Guid.NewGuid();

        await using var db = database.NewContext();
        db.MuscleGroups.Add(new MuscleGroup { Id = quads, Name = "Quads" });
        db.VolumeLandmarks.Add(new VolumeLandmark { Id = Guid.NewGuid(), MuscleGroupId = quads, Mev = 8, Mav = 12, Mrv = 20 });
        db.Profiles.Add(new Profile
        {
            Id = Guid.NewGuid(),
            UserId = database.UserId,
            Age = 30,
            BodyweightKg = 80m,
            ExperienceLevel = ExperienceLevel.Intermediate
        });
        db.Exercises.AddRange(
            new Exercise
            {
                Id = squat,
                Name = "Back Squat",
                Type = ExerciseType.Compound,
                Equipment = "Barbell",
                WeightStepKg = 2.5m,
                Muscles = [new ExerciseMuscle { MuscleGroupId = quads, Contribution = 1.0m }]
            },
            new Exercise
            {
                Id = hack,
                Name = "Hack Squat",
                Type = ExerciseType.Compound,
                Equipment = "Machine",
                WeightStepKg = 5m,
                Muscles = [new ExerciseMuscle { MuscleGroupId = quads, Contribution = 1.0m }]
            });
        db.OneRepMaxRecords.Add(new OneRepMaxRecord
        {
            Id = Guid.NewGuid(),
            UserId = database.UserId,
            ExerciseId = squat,
            ValueKg = 130m,
            Source = OneRepMaxSource.Manual,
            RecordedAt = DateTime.UtcNow.AddDays(-10)
        });

        var mesocycle = new Mesocycle
        {
            Id = Guid.NewGuid(),
            UserId = database.UserId,
            Name = "Blok",
            Goal = Goal.Hypertrophy,
            PeriodizationModel = PeriodizationModel.Flat,
            SetAllocation = allocation,
            ExperienceLevel = ExperienceLevel.Intermediate,
            StartDate = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc),
            IsActive = true
        };

        Guid weekOne = default, weekTwo = default, sessionOne = default, sessionTwo = default;
        for (var weekNumber = 1; weekNumber <= 4; weekNumber++)
        {
            var week = new TrainingWeek { Id = Guid.NewGuid(), WeekNumber = weekNumber, IsDeload = weekNumber == 4 };
            mesocycle.Weeks.Add(week);

            if (weekNumber > 2)
            {
                continue;
            }

            var session = new WorkoutSession
            {
                Id = Guid.NewGuid(),
                DayLabel = "Day A",
                Status = weekNumber == 1 ? SessionStatus.InProgress : SessionStatus.Planned
            };
            var squatPlan = Plan(squat, order: 1, weightKg: 100m);
            var hackPlan = Plan(hack, order: 2, weightKg: 80m);
            if (weekNumber == 1)
            {
                for (var number = 1; number <= 3; number++)
                {
                    squatPlan.SetLogs.Add(new SetLog
                    {
                        Id = Guid.NewGuid(),
                        SetNumber = number,
                        WeightKg = 100m,
                        Reps = 12,
                        Rir = 1,
                        PerformedAt = DateTime.UtcNow
                    });
                }
            }

            session.ExercisePlans.Add(squatPlan);
            session.ExercisePlans.Add(hackPlan);
            week.Sessions.Add(session);

            if (weekNumber == 1 && secondDayInWeekOne)
            {
                // Drugi dan iste nedelje propisuje deset serija za isti mišić: sa tri odrađene
                // to je trinaest, iznad cilja od 12 (MAV), pa balansiranje ima šta da skine.
                var dayB = new WorkoutSession { Id = Guid.NewGuid(), DayLabel = "Day B", Status = SessionStatus.Planned };
                var heavyPlan = Plan(squat, order: 1, weightKg: 100m);
                heavyPlan.TargetSets = 10;
                heavyPlan.PrescribedSets = 10;
                dayB.ExercisePlans.Add(heavyPlan);
                week.Sessions.Add(dayB);
            }

            if (weekNumber == 1)
            {
                weekOne = week.Id;
                sessionOne = session.Id;
            }
            else
            {
                weekTwo = week.Id;
                sessionTwo = session.Id;
            }
        }

        db.Mesocycles.Add(mesocycle);
        await db.SaveChangesAsync();
        return new Seed(squat, hack, weekOne, weekTwo, sessionOne, sessionTwo);
    }

    private static ExercisePlan Plan(Guid exerciseId, int order, decimal weightKg)
    {
        return new ExercisePlan
        {
            Id = Guid.NewGuid(),
            ExerciseId = exerciseId,
            Order = order,
            TargetSets = 3,
            PrescribedSets = 3,
            RepRangeMin = 8,
            RepRangeMax = 12,
            BaseRepRangeMin = 8,
            BaseRepRangeMax = 12,
            TargetRir = 1,
            TargetWeightKg = weightKg
        };
    }
}
