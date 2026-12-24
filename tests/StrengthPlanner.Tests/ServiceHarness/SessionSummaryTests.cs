using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.DTOs.Sessions;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// Rezime posle treninga (izveštaj o testiranju): zbir treninga, poređenje sa prošlim treningom istog dana,
/// neodrađene vežbe, najava deload-a i razlog kad težina pada uz rekord. Sve kroz pravi
/// <c>CompleteAsync</c>, da test vidi i da li pravilo iko zove.
/// </summary>
public class SessionSummaryTests
{
    private static readonly DateTime Start = new(2026, 12, 21, 17, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task TheSummary_AddsUpTheWorkout_AndCountsTheSetsOfEachExercise()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database);
        await LogAsync(database, block.Bench[1], 5m, (100m, 10, 1), (100m, 10, 1), (95m, 8, 1));

        var result = await CompleteAsync(database, block.DayA[1]);

        Assert.NotNull(result.Totals);
        Assert.Equal(1, result.Totals.WeekNumber);
        Assert.Equal(3, result.Totals.SetCount);
        // Deo telesne mase ulazi u tonažu, kao u analitici: 105 x 10, 105 x 10, 100 x 8.
        Assert.Equal(2900m, result.Totals.TonnageKg);
        Assert.Equal(20, result.Totals.DurationMinutes);
        Assert.Null(result.PreviousTotals);
        Assert.Equal([3, 0], result.Exercises.Select(exercise => exercise.SetCount));
    }

    [Fact]
    public async Task TheSummary_ComparesWithTheLastWorkoutOfTheSameDay()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database);
        await LogAsync(database, block.Bench[1], 0m, (90m, 10, 1));
        await FinishAsync(database, block.DayA[1]);
        await LogAsync(database, block.Bench[2], 0m, (100m, 10, 1), (100m, 10, 1));
        await FinishAsync(database, block.DayA[2]);
        // Drugi dan nije „prošli put“, iako je iz kasnije nedelje.
        await LogAsync(database, block.DayBBench, 0m, (50m, 10, 1));
        await FinishAsync(database, block.DayB);
        await LogAsync(database, block.Bench[4], 0m, (102.5m, 10, 1));
        // Ni isti dan drugog bloka, sa drugim propisom.
        await using (var db = database.NewContext())
        {
            var other = NewBlock(database.UserId);
            other.IsActive = false;
            var week = new TrainingWeek { Id = Guid.NewGuid(), WeekNumber = 3 };
            other.Weeks.Add(week);
            var session = NewSession("Day A");
            session.Status = SessionStatus.Completed;
            var plan = Plan(await db.ExercisePlans.Where(item => item.Id == block.Bench[4]).Select(item => item.ExerciseId).SingleAsync(), 1);
            plan.SetLogs.Add(new SetLog { Id = Guid.NewGuid(), SetNumber = 1, WeightKg = 40m, Reps = 10, Rir = 1, PerformedAt = Start });
            session.ExercisePlans.Add(plan);
            week.Sessions.Add(session);
            db.Mesocycles.Add(other);
            await db.SaveChangesAsync();
        }

        var result = await CompleteAsync(database, block.DayA[4]);

        Assert.NotNull(result.PreviousTotals);
        Assert.Equal(2, result.PreviousTotals.WeekNumber);
        Assert.Equal(2, result.PreviousTotals.SetCount);
        Assert.Equal(2000m, result.PreviousTotals.TonnageKg);
    }

    /// <summary>Deload je namerno lakši: niti se poredi sa trenažnim treningom, niti trenažni sa njim.</summary>
    [Fact]
    public async Task ADeload_IsLeftOutOfTheComparison_OnBothSides()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database);
        await LogAsync(database, block.Bench[1], 0m, (100m, 10, 1));
        await FinishAsync(database, block.DayA[1]);
        await SetDeloadAsync(database, block, week: 2);
        await LogAsync(database, block.Bench[2], 0m, (90m, 8, 3));

        var deload = await CompleteAsync(database, block.DayA[2]);
        Assert.Null(deload.PreviousTotals);

        await LogAsync(database, block.Bench[3], 0m, (100m, 10, 1));
        var after = await CompleteAsync(database, block.DayA[3]);
        Assert.Equal(1, after.PreviousTotals?.WeekNumber);
    }

    [Fact]
    public async Task BeforeADeload_TheSummaryNamesTheWeek_AndTheCauseOfTheDrop()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database);
        await SetDeloadAsync(database, block, week: 2);
        await LogAsync(database, block.Bench[1], 0m, (100m, 12, 1), (100m, 12, 1));

        var result = await CompleteAsync(database, block.DayA[1]);

        Assert.Equal(2, result.NextDeloadWeek);
        var bench = result.Exercises.Single(exercise => exercise.SetCount > 0);
        Assert.True(bench.WeightChangeKg < 0);
        Assert.Equal(nameof(LoadDropCause.Deload), bench.LoadDropCause);
        // Neodrađena vežba poredi planirano sa planiranim, pa razlog nema.
        var untouched = result.Exercises.Single(exercise => exercise.SetCount == 0);
        Assert.True(untouched.WeightChangeKg < 0);
        Assert.Null(untouched.LoadDropCause);
    }

    /// <summary>Preskočen trening je u spisku sledećih, ali se neće raditi (pregled #186).</summary>
    [Fact]
    public async Task ASkippedWorkout_IsNotTheNextOne_WhenADeloadIsAnnounced()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database);
        await SetDeloadAsync(database, block, week: 3);
        await using (var db = database.NewContext())
        {
            (await db.WorkoutSessions.SingleAsync(session => session.Id == block.DayA[2])).Status = SessionStatus.Skipped;
            await db.SaveChangesAsync();
        }

        await LogAsync(database, block.Bench[1], 0m, (100m, 10, 1));

        var result = await CompleteAsync(database, block.DayA[1]);

        // Najava i strelica govore o istom treningu, i njegov cilj je upisan: 90% podignutog.
        Assert.Equal(3, result.NextDeloadWeek);
        var bench = result.Exercises.Single(exercise => exercise.SetCount > 0);
        Assert.Equal(90m, bench.NextWeightKg);
        Assert.Equal(nameof(LoadDropCause.Deload), bench.LoadDropCause);
        await using var read = database.NewContext();
        Assert.Equal(90m, (await read.ExercisePlans.SingleAsync(plan => plan.Id == block.Bench[3])).TargetWeightKg);
        Assert.Equal(100m, (await read.ExercisePlans.SingleAsync(plan => plan.Id == block.Bench[2])).TargetWeightKg);
    }

    /// <summary>Kad je od kasnijih treninga ostao samo preskočen, sledećeg nema, pa se ni deload ne najavljuje.</summary>
    [Fact]
    public async Task ASkippedDeload_IsNotAnnounced()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database);
        await SetDeloadAsync(database, block, week: 4);
        await using (var db = database.NewContext())
        {
            (await db.WorkoutSessions.SingleAsync(session => session.Id == block.DayA[4])).Status = SessionStatus.Skipped;
            await db.SaveChangesAsync();
        }

        await LogAsync(database, block.Bench[3], 0m, (100m, 10, 1));

        Assert.Null((await CompleteAsync(database, block.DayA[3])).NextDeloadWeek);
    }

    /// <summary>
    /// Slučaj iz izveštaja: rekord i „75 kg ↓ −2.5“ na istoj vežbi. Prva serija je rekord, a poslednje dve su
    /// išle do otkaza daleko ispod opsega, pa je trening u celini bio teži od plana.
    /// </summary>
    [Fact]
    public async Task ARecordWithALowerNextLoad_CarriesTheReason()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database);
        await LogAsync(database, block.Bench[1], 0m, (100m, 9, 0), (100m, 5, 0), (100m, 4, 0));

        var result = await CompleteAsync(database, block.DayA[1]);

        var bench = result.Exercises.Single(exercise => exercise.SetCount > 0);
        Assert.True(bench.IsPr);
        Assert.True(bench.WeightChangeKg < 0);
        Assert.Equal(nameof(LoadDropCause.HarderThanPlanned), bench.LoadDropCause);
        Assert.Null(result.NextDeloadWeek);
    }

    /// <summary>
    /// Sledeća nedelja ima drugi propis, pa predlog polazi od maksimuma. Današnjih 140 kg je mnogo iznad 125 i 120, pa
    /// se još ne uzima (<c>OneRepMaxBaseline</c>), i to je razlog pada.
    /// </summary>
    [Fact]
    public async Task ARecordFarAboveEarlierEstimates_SaysThatItIsNotPlannedFromYet()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database);
        await using (var db = database.NewContext())
        {
            var next = await db.ExercisePlans.SingleAsync(plan => plan.Id == block.Bench[2]);
            next.RepRangeMin = 6;
            next.RepRangeMax = 10;
            db.OneRepMaxRecords.Add(new OneRepMaxRecord
            {
                Id = Guid.NewGuid(),
                UserId = database.UserId,
                ExerciseId = next.ExerciseId,
                ValueKg = 120m,
                Source = OneRepMaxSource.Estimated,
                RecordedAt = DateTime.UtcNow.AddDays(-5)
            });
            await db.SaveChangesAsync();
        }

        await LogAsync(database, block.Bench[1], 0m, (120m, 5, 0));

        var bench = (await CompleteAsync(database, block.DayA[1])).Exercises.Single(exercise => exercise.SetCount > 0);
        Assert.True(bench.IsPr);
        // 125 / (1 + 7/30) = 101.35, manje 2% za tri serije = 99.3, naniže.
        Assert.Equal(97.5m, bench.NextWeightKg);
        Assert.Equal(nameof(LoadDropCause.UnconfirmedRecord), bench.LoadDropCause);
    }

    /// <summary>
    /// Zapis nosi dve vrednosti: procenu koja se prikazuje i onu od koje se planira (100 kg x 8 uz RIR 1 na težini za tri serije).
    /// Ista težina i sledeće nedelje nije rekord, ma koliko serija bilo.
    /// </summary>
    [Fact]
    public async Task TheRecordKeepsBothValues_AndMoreSetsAtTheSameLoadAreNoRecord()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database);
        await using (var db = database.NewContext())
        {
            await db.OneRepMaxRecords.ExecuteDeleteAsync();
        }

        await LogAsync(database, block.Bench[1], 0m, (100m, 8, 1));
        await CompleteAsync(database, block.DayA[1]);
        await LogAsync(database, block.Bench[2], 0m, (100m, 8, 1), (100m, 8, 1), (100m, 8, 1));

        var bench = (await CompleteAsync(database, block.DayA[2])).Exercises.Single(exercise => exercise.SetCount > 0);

        Assert.False(bench.IsPr);
        Assert.Equal(130m, bench.E1Rm);
        await using var read = database.NewContext();
        Assert.Equal(
            [(130m, 132.65m), (130m, 132.65m)],
            (await read.OneRepMaxRecords.OrderBy(record => record.RecordedAt).ToListAsync())
                .Select(record => (record.ValueKg, record.PlanningKg)));
    }

    /// <summary>
    /// Rekord se meri prema prikazanoj vrednosti: 101 kg x 8 je 131,3, iznad 130 a ispod 132,65 od kog se planira.
    /// </summary>
    [Fact]
    public async Task ARecord_IsMeasuredAgainstTheShownValue()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database);
        await using (var db = database.NewContext())
        {
            await db.OneRepMaxRecords.ExecuteUpdateAsync(set => set
                .SetProperty(record => record.ValueKg, 130m)
                .SetProperty(record => record.PlanningKg, 132.65m));
        }

        await LogAsync(database, block.Bench[1], 0m, (101m, 8, 1));

        var bench = (await CompleteAsync(database, block.DayA[1])).Exercises.Single(exercise => exercise.SetCount > 0);

        Assert.True(bench.IsPr);
    }

    /// <summary>
    /// Sledeća nedelja sa drugim propisom (tri serije od 6 uz RIR 1) polazi od vrednosti za planiranje: 132,65 daje 105, a prikazanih
    /// 130 samo 102,5. Tako je i kad je ta vrednost iz ovog treninga i kad je iz ranijeg zapisa.
    /// </summary>
    [Theory]
    [InlineData(3, 100, null, null)]
    [InlineData(1, 97.5, 130.0, 132.65)]
    public async Task TheNextLoad_IsPlannedFromThePlanningValue(
        int sets, decimal weightKg, double? earlierKg, double? earlierPlanningKg)
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database);
        await using (var db = database.NewContext())
        {
            if (earlierKg is null)
            {
                await db.OneRepMaxRecords.ExecuteDeleteAsync();
            }
            else
            {
                await db.OneRepMaxRecords.ExecuteUpdateAsync(set => set
                    .SetProperty(record => record.ValueKg, (decimal)earlierKg)
                    .SetProperty(record => record.PlanningKg, (decimal?)earlierPlanningKg));
            }

            var next = await db.ExercisePlans.SingleAsync(plan => plan.Id == block.Bench[2]);
            next.RepRangeMin = 6;
            next.RepRangeMax = 10;
            await db.SaveChangesAsync();
        }

        await LogAsync(database, block.Bench[1], 0m, Enumerable.Repeat((weightKg, 8, 1), sets).ToArray());
        await CompleteAsync(database, block.DayA[1]);

        await using var read = database.NewContext();
        Assert.Equal(105m, (await read.ExercisePlans.SingleAsync(plan => plan.Id == block.Bench[2])).TargetWeightKg);
    }

    /// <summary>
    /// Druga nedelja traži pet serija istog propisa, a težinu preuzima iz prve, gde je računata za tri: 100 kg x 8 uz RIR 1 je i
    /// tamo 132,65. Kad prva nije odrađena, ili je bila deload, drugi dan, ili je tražila drugo, računata je za pet: 135,42.
    /// </summary>
    [Theory]
    [InlineData("", 132.65)]
    [InlineData("preskočen", 135.42)]
    [InlineData("bez serija", 135.42)]
    [InlineData("deload", 135.42)]
    [InlineData("drugi propis", 135.42)]
    [InlineData("drugi dan", 135.42)]
    public async Task ThePlanningValue_IsReadForTheSetsTheLoadWasWorkedOutFor(string firstWeek, decimal expectedKg)
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database);
        if (firstWeek != "bez serija")
        {
            await LogAsync(database, block.Bench[1], 0m, (100m, 8, 1));
        }

        await FinishAsync(database, block.DayA[1]);
        if (firstWeek == "deload")
        {
            await SetDeloadAsync(database, block, 1);
        }

        await using (var db = database.NewContext())
        {
            (await db.ExercisePlans.SingleAsync(plan => plan.Id == block.Bench[2])).PrescribedSets = 5;
            if (firstWeek == "drugi propis")
            {
                (await db.ExercisePlans.SingleAsync(plan => plan.Id == block.Bench[1])).RepRangeMin = 6;
            }

            var first = await db.WorkoutSessions.SingleAsync(session => session.Id == block.DayA[1]);
            first.Status = firstWeek == "preskočen" ? SessionStatus.Skipped : first.Status;
            first.DayLabel = firstWeek == "drugi dan" ? "Day B" : first.DayLabel;

            await db.SaveChangesAsync();
        }

        await LogAsync(database, block.Bench[2], 0m, (100m, 8, 1), (100m, 8, 1));
        await CompleteAsync(database, block.DayA[2]);

        await using var read = database.NewContext();
        Assert.Equal(
            expectedKg,
            (await read.OneRepMaxRecords.SingleAsync(record => record.Source == OneRepMaxSource.Estimated)).PlanningKg);
    }

    /// <summary>Trening odrađen preko reda ne pita kasniju nedelju: njena težina nije od nje preuzeta.</summary>
    [Fact]
    public async Task ALaterWeekDoneFirst_SaysNothingAboutTheEarlierLoad()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database);
        await using (var db = database.NewContext())
        {
            (await db.ExercisePlans.SingleAsync(plan => plan.Id == block.Bench[2])).PrescribedSets = 5;
            await db.SaveChangesAsync();
        }

        await LogAsync(database, block.Bench[2], 0m, (100m, 8, 1));
        await FinishAsync(database, block.DayA[2]);
        await LogAsync(database, block.Bench[1], 0m, (100m, 8, 1));
        await CompleteAsync(database, block.DayA[1]);

        await using var read = database.NewContext();
        Assert.Equal(
            132.65m,
            (await read.OneRepMaxRecords.SingleAsync(record => record.Source == OneRepMaxSource.Estimated)).PlanningKg);
    }

    private sealed record Block(
        IReadOnlyDictionary<int, Guid> DayA,
        IReadOnlyDictionary<int, Guid> Bench,
        Guid DayB,
        Guid DayBBench);

    private static async Task<CompleteSessionResultDto> CompleteAsync(SqliteDatabase database, Guid sessionId)
    {
        await using var context = database.NewContext();
        return await SessionCompletionTests.NewService(context)
            .CompleteAsync(database.UserId, sessionId, null, CancellationToken.None);
    }

    /// <summary>Trening odrađen ranije: samo stanje, da se progresija između nedelja ne meša u poređenje.</summary>
    private static async Task FinishAsync(SqliteDatabase database, Guid sessionId)
    {
        await using var db = database.NewContext();
        (await db.WorkoutSessions.SingleAsync(session => session.Id == sessionId)).Status = SessionStatus.Completed;
        await db.SaveChangesAsync();
    }

    private static async Task SetDeloadAsync(SqliteDatabase database, Block block, int week)
    {
        await using var db = database.NewContext();
        var sessionId = block.DayA[week];
        (await db.TrainingWeeks.SingleAsync(candidate => candidate.Sessions.Any(session => session.Id == sessionId)))
            .IsDeload = true;
        await db.SaveChangesAsync();
    }

    /// <summary>Serije na deset minuta razmaka; trening je u toku.</summary>
    private static async Task LogAsync(
        SqliteDatabase database,
        Guid planId,
        decimal bodyweightLoadKg,
        params (decimal WeightKg, int Reps, int Rir)[] sets)
    {
        await using var db = database.NewContext();
        var plan = await db.ExercisePlans
            .Include(candidate => candidate.WorkoutSession)
            .SingleAsync(candidate => candidate.Id == planId);
        plan.WorkoutSession.Status = SessionStatus.InProgress;
        db.SetLogs.AddRange(sets.Select((set, index) => new SetLog
        {
            Id = Guid.NewGuid(),
            ExercisePlanId = planId,
            SetNumber = index + 1,
            WeightKg = set.WeightKg,
            Reps = set.Reps,
            Rir = set.Rir,
            IsFailure = set.Rir == 0,
            BodyweightLoadKg = bodyweightLoadKg,
            PerformedAt = Start.AddMinutes(10 * index)
        }));
        await db.SaveChangesAsync();
    }

    /// <summary>Četiri trenažne nedelje: Day A sa dve vežbe u svakoj, i Day B u trećoj.</summary>
    private static async Task<Block> SeedAsync(SqliteDatabase database)
    {
        var bench = database.AddExercise("Bench Press");
        var row = database.AddExercise("Row");
        await using var db = database.NewContext();
        db.OneRepMaxRecords.Add(new OneRepMaxRecord
        {
            Id = Guid.NewGuid(),
            UserId = database.UserId,
            ExerciseId = bench,
            ValueKg = 125m,
            Source = OneRepMaxSource.Manual,
            RecordedAt = DateTime.UtcNow.AddDays(-10)
        });

        var mesocycle = NewBlock(database.UserId);
        var dayA = new Dictionary<int, Guid>();
        var benchPlans = new Dictionary<int, Guid>();
        Guid dayB = default, dayBBench = default;

        for (var weekNumber = 1; weekNumber <= 4; weekNumber++)
        {
            var week = new TrainingWeek { Id = Guid.NewGuid(), WeekNumber = weekNumber };
            mesocycle.Weeks.Add(week);
            var session = NewSession("Day A");
            var benchPlan = Plan(bench, 1);
            session.ExercisePlans.Add(benchPlan);
            session.ExercisePlans.Add(Plan(row, 2));
            week.Sessions.Add(session);
            dayA[weekNumber] = session.Id;
            benchPlans[weekNumber] = benchPlan.Id;

            if (weekNumber == 3)
            {
                var other = NewSession("Day B");
                var otherPlan = Plan(bench, 1);
                other.ExercisePlans.Add(otherPlan);
                week.Sessions.Add(other);
                dayB = other.Id;
                dayBBench = otherPlan.Id;
            }
        }

        db.Mesocycles.Add(mesocycle);
        await db.SaveChangesAsync();
        return new Block(dayA, benchPlans, dayB, dayBBench);
    }

    private static Mesocycle NewBlock(Guid userId)
    {
        return new Mesocycle
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = "Blok",
            Goal = Goal.Hypertrophy,
            PeriodizationModel = PeriodizationModel.Flat,
            SetAllocation = SetAllocation.FollowTemplate,
            ExperienceLevel = ExperienceLevel.Intermediate,
            StartDate = Start,
            IsActive = true
        };
    }

    private static WorkoutSession NewSession(string dayLabel)
    {
        return new WorkoutSession { Id = Guid.NewGuid(), DayLabel = dayLabel, Status = SessionStatus.Planned };
    }

    private static ExercisePlan Plan(Guid exerciseId, int order)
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
            TargetWeightKg = 100m
        };
    }
}
