using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Analytics;
using StrengthPlanner.Infrastructure.Mesocycles;
using StrengthPlanner.Infrastructure.TrainingLogs;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// Težina koju ekran pokazuje za trening bez upisanog cilja, jer isti dan prethodne nedelje nije odrađen. Svaki slučaj je
/// nađen u pregledima #200, gde je pravilo prvo krpljeno slučaj po slučaj.
///
/// Blok: prva nedelja odrađena, druga preskočena, treća se otvara. Bočno podizanje, korak 2 kg.
/// </summary>
public class UnfinishedWeekLoadTests
{
    private static readonly (int Min, int Max, int Rir) Week = (8, 12, 1);

    /// <summary>
    /// 8 kg dve nedelje po 12 ponavljanja uz RIR 2 je maksimum od 11,73 kg, a on za 8 uz RIR 1 daje 9. Na najbliži korak je to
    /// bilo 10 kg i četiri ponavljanja; naniže ostaje 8. Prva nedelja je rađena drugačije nego što je planirano (6 kg), i taj
    /// plan više ne govori ništa.
    /// </summary>
    [Fact]
    public async Task TheLoadFromTheMaximum_IsRoundedDown()
    {
        var shown = await OpenAsync(new Case(Planned: 6m, Lifted: (8m, 12, 2), WaitingKg: null, Skipped: (8, 12, 2), Opened: Week));

        Assert.Equal((8m, false), shown);
    }

    /// <summary>
    /// Tri serije: maksimum od 100 kg za 8 uz RIR 1 daje 76,9, manje 2% za drugu i treću 75,4. Bez popusta bi bilo 76.
    /// </summary>
    [Theory]
    [InlineData(null, 74)]
    // Vrednost za planiranje ima prednost nad prikazanom: 103,1 daje 77,7.
    [InlineData(103.1, 76)]
    public async Task TheLoadFromTheMaximum_CountsTheSetsOfTheWeek(double? planningKg, decimal expectedKg)
    {
        using var database = new SqliteDatabase();
        var ids = await SeedAsync(database, new Case(
            Planned: null, Lifted: null, WaitingKg: null, Skipped: Week, Opened: Week, TypedMaximumKg: 100m));
        await using (var db = database.NewContext())
        {
            await db.OneRepMaxRecords.ExecuteUpdateAsync(set => set.SetProperty(record => record.PlanningKg, (decimal?)planningKg));
        }

        Assert.Equal((expectedKg, false), await ShowAsync(database, ids.Opened));
    }

    /// <summary>
    /// 14 kg x 12 uz RIR 2 je zaradilo 16 kg, a maksimum daje 15,8. Korak čeka kad je trening preskočen, i kad je vežba tada bila
    /// zamenjena samo za taj trening, i kad sledeća nedelja traži manju rezervu.
    /// </summary>
    [Theory]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public async Task AnEarnedStep_WaitsForItsWorkout(int skippedRir, bool swapped)
    {
        var shown = await OpenAsync(new Case(
            Planned: 14m, Lifted: (14m, 12, 2), WaitingKg: 16m, Skipped: (8, 12, skippedRir), Opened: Week, Swapped: swapped));

        Assert.Equal((16m, true), shown);
    }

    /// <summary>
    /// Vežbač posle preskočenog treninga unese maksimum od 12 kg (povreda, pauza). Težina od 16 kg više nije istina: za 8 uz RIR 1
    /// ostaje 8 kg. Isto važi i kad je vežba na preskočenom treningu bila zamenjena.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ANewTypedMaximum_IsNotIgnored(bool swapped)
    {
        var shown = await OpenAsync(new Case(
            Planned: 14m, Lifted: (14m, 12, 2), WaitingKg: 16m, Skipped: Week, Opened: Week, Swapped: swapped, TypedMaximumKg: 12m));

        Assert.Equal((8m, false), shown);
    }

    /// <summary>Isto važi i za opseg preko Epley granice: 12 kg za 12 uz RIR 1 daje 8,4, a ne 16 koliko je čekalo.</summary>
    [Fact]
    public async Task ANewTypedMaximum_WinsOverALongRangeToo()
    {
        var shown = await OpenAsync(new Case(
            Planned: 14m, Lifted: (14m, 20, 1), WaitingKg: 16m, Skipped: (12, 20, 1), Opened: (12, 20, 1), TypedMaximumKg: 12m));

        Assert.Equal((8m, false), shown);
    }

    /// <summary>
    /// Ista vežba drugog dana ide na 3-5 i za ovu nedelju već ima upisanu težinu. Korak zarađen na 8-12 i dalje čeka: drugi dan
    /// sa drugim propisom o njemu ne govori.
    /// </summary>
    [Fact]
    public async Task AWaitingLoad_IsNotHiddenByAnotherDay()
    {
        var shown = await OpenAsync(new Case(
            Planned: 14m, Lifted: (14m, 12, 2), WaitingKg: 16m, Skipped: Week, Opened: Week, OtherDayKg: 18m, OtherDayInOpenedWeek: true));

        Assert.Equal((16m, true), shown);
    }

    /// <summary>
    /// Test-serija mnogo iznad dve starije procene se ne uzima dok je trening ne potvrdi, pa ne sme ni da ukine težinu koja
    /// čeka: bolja test-serija bi inače spustila predlog sa 20 na 16 kg.
    /// </summary>
    [Fact]
    public async Task ATestSetTheMaximumSetsAside_ChangesNothing()
    {
        var shown = await OpenAsync(new Case(
            Planned: 20m, Lifted: (20m, 18, 1), WaitingKg: 20m, Skipped: (10, 20, 1), Opened: (10, 20, 1),
            OlderEstimateKg: 22m, SecondOlderEstimateKg: 21.5m, TestSetKg: 31m));

        Assert.Equal((20m, true), shown);
    }

    /// <summary>
    /// Težinu prve nedelje upisuje generator, iz maksimuma od pre bloka. Vežbač je taj dan preskočio, a istu vežbu drugog dana
    /// radio lakše: maksimum je sada 20,53, pa 16 kg iz stare procene nije zarađeno i ne čeka.
    /// </summary>
    [Fact]
    public async Task AGeneratedLoad_DoesNotWait()
    {
        var shown = await OpenAsync(new Case(
            Planned: 24m, Lifted: null, WaitingKg: null, Skipped: Week, Opened: Week, OtherDayKg: 14m, OtherDayLiftedReps: 12));

        Assert.Equal((14m, false), shown);
    }

    /// <summary>Isti propis, a težina koja čeka je manja od one iz maksimuma: posle slabog treninga je spuštena, i to važi.</summary>
    [Fact]
    public async Task ALoadThatWasTakenDown_StaysDown()
    {
        var shown = await OpenAsync(new Case(
            Planned: 30m, Lifted: (30m, 8, 0), WaitingKg: 26m, Skipped: Week, Opened: Week, OlderEstimateKg: 40m));

        Assert.Equal((26m, true), shown);
    }

    /// <summary>
    /// Deload je 90% onoga što bi dan dobio kao trenažan. U bloku održavanja se RIR menja samo sa 3 na 4, pa je iz maksimuma
    /// ostajala skoro puna težina.
    /// </summary>
    [Fact]
    public async Task ADeloadAfterASkippedWorkout_IsNinetyPercentOfTheTrainingLoad()
    {
        var shown = await OpenAsync(new Case(
            Planned: 40m, Lifted: (40m, 10, 3), WaitingKg: 40m, Skipped: (8, 12, 3), Opened: (8, 12, 4), Deload: true));

        Assert.Equal((36m, true), shown);
    }

    /// <summary>
    /// Kad deload polazi od maksimuma, računa se trenažna nedelja sa svojim serijama: 100 kg za tri serije od 8 uz RIR 1 je 75,4,
    /// dakle 74, pa 90% od toga. Bez popusta bi bilo 76, pa 68.
    /// </summary>
    [Fact]
    public async Task ADeloadFromTheMaximum_CountsTheSetsOfTheTrainingWeek()
    {
        var shown = await OpenAsync(new Case(
            Planned: null, Lifted: null, WaitingKg: null, Skipped: Week, Opened: (8, 12, 3), Deload: true, TypedMaximumKg: 100m));

        Assert.Equal((66m, false), shown);
    }

    /// <summary>
    /// Ista vežba drugog dana ide na 3-5 sa 50 kg. Deload dana koji ide na 10-12 ne sme da bude 90% od toga, nego od težine za
    /// svoj propis: maksimum od 58,33 kg za 10 uz RIR 2 daje 41,7, dakle 40, pa 36.
    /// </summary>
    [Fact]
    public async Task ADeload_DoesNotReadAnotherDaysPrescription()
    {
        var shown = await OpenAsync(new Case(
            Planned: 40m, Lifted: (50m, 3, 2), WaitingKg: null, Skipped: (10, 12, 2), Opened: (10, 12, 4), Deload: true, OtherDayKg: 50m));

        Assert.Equal((36m, false), shown);
    }

    /// <summary>
    /// Vežba je u ovaj dan došla tek sa deload-om, a do sada je rađena samo drugog dana na 3-5. Nema trenažnog propisa ovog dana,
    /// pa težinu daje maksimum za sam deload: 58,33 kg za 10 uz RIR 4 je 39,8, dakle 38.
    /// </summary>
    [Fact]
    public async Task ADeloadOfAnExerciseNewToTheDay_ReadsTheMaximum()
    {
        var shown = await OpenAsync(new Case(
            Planned: 50m, Lifted: (50m, 3, 2), WaitingKg: 50m, Skipped: (3, 5, 2), Opened: (10, 12, 4), Deload: true, EarlierDay: "Day B"));

        Assert.Equal((38m, false), shown);
    }

    /// <summary>
    /// Opseg preko Epley granice: maksimum potiče iz stare, lakše serije, pa govori ranija težina - i kad je trening odrađen, a
    /// sledećoj nedelji nije upisana.
    /// </summary>
    [Theory]
    [InlineData(20)]
    [InlineData(null)]
    public async Task ALongRange_ReadsTheEarlierLoad(int? waitingKg)
    {
        var shown = await OpenAsync(new Case(
            Planned: 20m, Lifted: (20m, 18, 1), WaitingKg: waitingKg, Skipped: (10, 20, 1), Opened: (10, 20, 1), OlderEstimateKg: 22m));

        Assert.Equal((20m, true), shown);
    }

    /// <summary>
    /// U bloku još ništa nije podignuto, pa težinu zamenjene vežbe nije upisala progresija nego generator, iz maksimuma koji je
    /// tada važio. Čita se maksimum: 12 kg za 8 uz RIR 1 daje 8.
    /// </summary>
    [Fact]
    public async Task BeforeAnythingIsLifted_TheMaximumDecides()
    {
        var shown = await OpenAsync(new Case(
            Planned: null, Lifted: null, WaitingKg: 16m, Skipped: Week, Opened: Week, Swapped: true, TypedMaximumKg: 12m));

        Assert.Equal((8m, false), shown);
    }

    /// <summary>
    /// Trening u kome vežba nije ni planirana sa težinom ni rađena sledećoj nedelji ne upisuje ništa: ekran tamo pokazuje isto
    /// što bi pokazao i pre, umesto broja iz maksimuma koji ne zna za težinu koja čeka.
    /// </summary>
    [Fact]
    public async Task FinishingWithoutTheExercise_LeavesTheWaitingLoadToTheScreen()
    {
        using var database = new SqliteDatabase();
        var ids = await SeedAsync(database, new Case(
            Planned: 14m, Lifted: (14m, 12, 2), WaitingKg: 16m, Skipped: Week, Opened: Week, AddWeekFour: true));

        await StartWithAnotherExerciseAsync(database, ids.Opened);

        await using (var db = database.NewContext())
        {
            await SessionCompletionTests.NewService(db).CompleteAsync(database.UserId, ids.Opened, null, CancellationToken.None);
        }

        Assert.Null(await StoredAsync(database, ids.WeekFour));
        Assert.Equal((16m, true), await ShowAsync(database, ids.WeekFour));
    }

    /// <summary>
    /// Serije od 40 kg su upisane pogrešnoj vežbi, pa je sledeća nedelja dobila težinu iz njih. Kad se ispravkom obrišu, nestaje i
    /// ta težina: trening tu vežbu nema ni planiranu ni rađenu sa težinom.
    /// </summary>
    [Fact]
    public async Task ACorrectionThatDeletesTheSets_TakesTheirLoadBack()
    {
        using var database = new SqliteDatabase();
        var ids = await SeedAsync(database, new Case(
            Planned: null, Lifted: null, WaitingKg: null, Skipped: Week, Opened: Week, TypedMaximumKg: 14m, AddWeekFour: true));
        await StartWithAnotherExerciseAsync(database, ids.Opened);
        await using (var db = database.NewContext())
        {
            var plan = await db.ExercisePlans.SingleAsync(item =>
                item.WorkoutSessionId == ids.Opened && item.Exercise.Name == "Lateral Raise");
            db.SetLogs.Add(new SetLog
            {
                Id = Guid.NewGuid(), ExercisePlanId = plan.Id, SetNumber = 1, WeightKg = 40m, Reps = 8, Rir = 1, PerformedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        await using (var db = database.NewContext())
        {
            await SessionCompletionTests.NewService(db).CompleteAsync(database.UserId, ids.Opened, null, CancellationToken.None);
        }

        Assert.Equal(40m, await StoredAsync(database, ids.WeekFour));

        await using (var db = database.NewContext())
        {
            await db.SetLogs.Where(set => set.WeightKg == 40m).ExecuteDeleteAsync();
            await db.WorkoutSessions.Where(session => session.Id == ids.Opened)
                .ExecuteUpdateAsync(set => set.SetProperty(session => session.RevisionPending, true));
        }

        await using (var db = database.NewContext())
        {
            await SessionCompletionTests.NewRevisionService(db).ReviseAsync(database.UserId, ids.Opened, CancellationToken.None);
        }

        Assert.Null(await StoredAsync(database, ids.WeekFour));
    }

    /// <summary>
    /// Prva nedelja se završava posle druge, a u njoj ova vežba nije ni planirana ni rađena sa težinom. Težinu treće nedelje je
    /// upisala druga, pa ostaje.
    /// </summary>
    [Fact]
    public async Task FinishingAnEarlierWeekLate_KeepsWhatALaterWeekWrote()
    {
        using var database = new SqliteDatabase();
        var ids = await SeedAsync(database, new Case(
            Planned: null, Lifted: null, WaitingKg: null, Skipped: Week, Opened: Week, AddWeekFour: true));
        await StartWithAnotherExerciseAsync(database, ids.Opened);
        await using (var db = database.NewContext())
        {
            await db.ExercisePlans.Where(plan => plan.WorkoutSessionId == ids.WeekFour)
                .ExecuteUpdateAsync(set => set.SetProperty(plan => plan.TargetWeightKg, 20m));
        }

        await using (var db = database.NewContext())
        {
            await SessionCompletionTests.NewService(db).CompleteAsync(database.UserId, ids.Opened, null, CancellationToken.None);
        }

        Assert.Equal(20m, await StoredAsync(database, ids.WeekFour));
    }

    private static async Task<decimal?> StoredAsync(SqliteDatabase database, Guid sessionId)
    {
        await using var db = database.NewContext();
        return await db.ExercisePlans
            .Where(plan => plan.WorkoutSessionId == sessionId)
            .Select(plan => plan.TargetWeightKg)
            .SingleAsync();
    }

    /// <summary>Započinje trening u kome je druga vežba odrađena: trening bez ijedne serije se računa kao preskočen.</summary>
    private static async Task StartWithAnotherExerciseAsync(SqliteDatabase database, Guid sessionId)
    {
        await using var db = database.NewContext();
        var opened = await db.WorkoutSessions.SingleAsync(session => session.Id == sessionId);
        opened.Status = SessionStatus.InProgress;

        var cable = await db.Exercises.Where(item => item.Name == "Cable Lateral Raise").Select(item => item.Id).SingleAsync();
        var other = Plan(cable, Week, 10m);
        other.WorkoutSessionId = opened.Id;
        other.Order = 2;
        other.SetLogs.Add(new SetLog { Id = Guid.NewGuid(), SetNumber = 1, WeightKg = 10m, Reps = 10, Rir = 1, PerformedAt = DateTime.UtcNow });
        db.ExercisePlans.Add(other);
        await db.SaveChangesAsync();
    }

    private sealed record Case(
        decimal? Planned,
        (decimal Kg, int Reps, int Rir)? Lifted,
        decimal? WaitingKg,
        (int Min, int Max, int Rir) Skipped,
        (int Min, int Max, int Rir) Opened,
        bool Deload = false,
        bool Swapped = false,
        decimal? TypedMaximumKg = null,
        decimal? OlderEstimateKg = null,
        decimal? SecondOlderEstimateKg = null,
        decimal? TestSetKg = null,
        decimal? OtherDayKg = null,
        bool OtherDayInOpenedWeek = false,
        int? OtherDayLiftedReps = null,
        bool AddWeekFour = false,
        string EarlierDay = "Day A");

    private static async Task<(decimal? Kg, bool IsCarried)> OpenAsync(Case setup)
    {
        using var database = new SqliteDatabase();
        return await ShowAsync(database, (await SeedAsync(database, setup)).Opened);
    }

    private static async Task<(decimal? Kg, bool IsCarried)> ShowAsync(SqliteDatabase database, Guid sessionId)
    {
        await using var db = database.NewContext();
        var session = await SessionCompletionTests.NewService(db)
            .GetByIdAsync(database.UserId, sessionId, CancellationToken.None);
        var plan = session.ExercisePlans.Single(item => item.ExerciseName == "Lateral Raise");

        return (plan.TargetWeightKg, plan.TargetWeightIsCarried);
    }

    private static async Task<(Guid Opened, Guid WeekFour)> SeedAsync(SqliteDatabase database, Case setup)
    {
        var liftedAt = DateTime.UtcNow.AddDays(-14);
        var muscle = Guid.NewGuid();
        var raise = Guid.NewGuid();
        var cable = Guid.NewGuid();
        var firstSession = Guid.NewGuid();

        await using var db = database.NewContext();
        db.MuscleGroups.Add(new MuscleGroup { Id = muscle, Name = "Side Delts" });
        db.Exercises.AddRange(Isolation(raise, "Lateral Raise"), Isolation(cable, "Cable Lateral Raise"));

        var first = Session(
            setup.EarlierDay, setup.Lifted is null ? SessionStatus.Skipped : SessionStatus.Completed, Plan(raise, setup.Skipped, setup.Planned));
        first.Id = firstSession;
        if (setup.Lifted is { } set)
        {
            first.ExercisePlans.Single().SetLogs.Add(new SetLog
            {
                Id = Guid.NewGuid(),
                SetNumber = 1,
                WeightKg = set.Kg,
                Reps = set.Reps,
                Rir = set.Rir,
                PerformedAt = liftedAt
            });
        }

        var skippedPlan = Plan(raise, setup.Skipped, setup.WaitingKg);
        if (setup.Swapped)
        {
            (skippedPlan.ExerciseId, skippedPlan.TargetWeightKg) = (cable, null);
            (skippedPlan.ReplacedExerciseId, skippedPlan.ReplacedTargetWeightKg) = (raise, setup.WaitingKg);
        }

        var skipped = Session(setup.EarlierDay, setup.Swapped ? SessionStatus.Completed : SessionStatus.Skipped, skippedPlan);
        var opened = Session("Day A", SessionStatus.Planned, Plan(raise, setup.Opened, null));
        var weekFour = Session("Day A", SessionStatus.Planned, Plan(raise, setup.Opened, null));

        var weeks = new List<TrainingWeek>
        {
            new() { Id = Guid.NewGuid(), WeekNumber = 1, Sessions = [first] },
            new() { Id = Guid.NewGuid(), WeekNumber = 2, Sessions = [skipped] },
            new() { Id = Guid.NewGuid(), WeekNumber = 3, IsDeload = setup.Deload, Sessions = [opened] }
        };
        if (setup.OtherDayKg is not null)
        {
            var other = Session("Day B", SessionStatus.Planned, Plan(raise, (3, 5, 2), setup.OtherDayKg));
            weeks[setup.OtherDayInOpenedWeek ? 2 : 1].Sessions.Add(other);

            if (setup.OtherDayLiftedReps is { } reps)
            {
                other.Status = SessionStatus.Completed;
                other.ExercisePlans.Single().SetLogs.Add(new SetLog
                {
                    Id = Guid.NewGuid(),
                    SetNumber = 1,
                    WeightKg = setup.OtherDayKg.Value,
                    Reps = reps,
                    Rir = 2,
                    PerformedAt = liftedAt
                });
                AddRecord(
                    Math.Round(setup.OtherDayKg.Value * (32 + reps) / 30m, 2), OneRepMaxSource.Estimated, liftedAt, other.Id);
            }
        }

        if (setup.AddWeekFour)
        {
            weeks.Add(new TrainingWeek { Id = Guid.NewGuid(), WeekNumber = 4, Sessions = [weekFour] });
        }

        db.Mesocycles.Add(new Mesocycle
        {
            Id = Guid.NewGuid(),
            UserId = database.UserId,
            Name = "Blok",
            Goal = Goal.Hypertrophy,
            ExperienceLevel = ExperienceLevel.Intermediate,
            StartDate = DateTime.UtcNow.Date.AddDays(-14),
            IsActive = true,
            Weeks = weeks
        });

        // Procena iz odrađenog treninga, kakvu upisuje njegov završetak: samo iz serije do 12 ponavljanja.
        if (setup.Lifted is { Reps: <= 12 } lifted)
        {
            AddRecord(
                Math.Round(lifted.Kg * (30 + lifted.Reps + lifted.Rir) / 30m, 2),
                OneRepMaxSource.Estimated,
                liftedAt.AddMinutes(30),
                firstSession);
        }

        if (setup.OlderEstimateKg is { } older)
        {
            AddRecord(older, OneRepMaxSource.Estimated, liftedAt.AddDays(-7), null);
        }

        if (setup.SecondOlderEstimateKg is { } secondOlder)
        {
            AddRecord(secondOlder, OneRepMaxSource.Estimated, liftedAt.AddDays(-9), null);
        }

        if (setup.TestSetKg is { } testSet)
        {
            AddRecord(testSet, OneRepMaxSource.Estimated, DateTime.UtcNow.AddMinutes(-5), null);
        }

        if (setup.TypedMaximumKg is { } typed)
        {
            AddRecord(typed, OneRepMaxSource.Manual, DateTime.UtcNow.AddMinutes(-5), null);
        }

        await db.SaveChangesAsync();
        return (opened.Id, weekFour.Id);

        Exercise Isolation(Guid id, string name) => new()
        {
            Id = id,
            Name = name,
            Type = ExerciseType.Isolation,
            Equipment = "Dumbbell",
            WeightStepKg = 2m,
            Muscles = [new ExerciseMuscle { MuscleGroupId = muscle, Contribution = 1.0m }]
        };

        void AddRecord(decimal valueKg, OneRepMaxSource source, DateTime recordedAt, Guid? sessionId) =>
            db.OneRepMaxRecords.Add(new OneRepMaxRecord
            {
                Id = Guid.NewGuid(),
                UserId = database.UserId,
                ExerciseId = raise,
                ValueKg = valueKg,
                Source = source,
                RecordedAt = recordedAt,
                WorkoutSessionId = sessionId
            });
    }

    private static WorkoutSession Session(string day, SessionStatus status, ExercisePlan plan) =>
        new() { Id = Guid.NewGuid(), DayLabel = day, Status = status, ExercisePlans = [plan] };

    private static ExercisePlan Plan(Guid exerciseId, (int Min, int Max, int Rir) prescription, decimal? targetKg) => new()
    {
        Id = Guid.NewGuid(),
        ExerciseId = exerciseId,
        Order = 1,
        TargetSets = 3,
        PrescribedSets = 3,
        RepRangeMin = prescription.Min,
        RepRangeMax = prescription.Max,
        BaseRepRangeMin = prescription.Min,
        BaseRepRangeMax = prescription.Max,
        TargetRir = prescription.Rir,
        TargetWeightKg = targetKg
    };
}
