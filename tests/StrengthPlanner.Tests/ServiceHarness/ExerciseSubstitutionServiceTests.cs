using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Analytics;
using StrengthPlanner.Infrastructure.Mesocycles;
using StrengthPlanner.Infrastructure.Persistence;
using StrengthPlanner.Infrastructure.TrainingLogs;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// Zamena vežbe za ostatak bloka (A2): isti dan, od izabranog treninga do kraja bloka, samo u
/// treninzima koji čekaju. Prošlost i drugi dani ostaju.
/// </summary>
public class ExerciseSubstitutionServiceTests
{
    private static readonly Guid Quads = Guid.NewGuid();
    private static readonly Guid Hamstrings = Guid.NewGuid();
    private static readonly Guid BackSquat = Guid.NewGuid();
    private static readonly Guid FrontSquat = Guid.NewGuid();
    private static readonly Guid SplitSquat = Guid.NewGuid();
    private static readonly Guid LegCurl = Guid.NewGuid();

    [Fact]
    public async Task TheSwap_ReachesEveryPendingSessionOfTheDay_AndNothingElse()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.TargetVolume);

        await using (var context = database.NewContext())
        {
            var sessionId = await Service(context).SubstituteAsync(database.UserId, block.WeekTwoSquat, FrontSquat);
            Assert.Equal(block.WeekTwoSession, sessionId);
        }

        await using var read = database.NewContext();
        var squatPlans = read.ExercisePlans
            .Where(plan => plan.Order == 1)
            .Select(plan => new
            {
                plan.WorkoutSession.TrainingWeek.WeekNumber,
                plan.WorkoutSession.DayLabel,
                plan.ExerciseId,
                plan.TargetWeightKg
            })
            .ToList()
            .OrderBy(plan => plan.DayLabel).ThenBy(plan => plan.WeekNumber)
            .Select(plan => $"{plan.DayLabel} w{plan.WeekNumber}: {Name(plan.ExerciseId)} {plan.TargetWeightKg?.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) ?? "-"}");

        Assert.Equal(
            [
                "Day A w1: Back Squat 100",
                "Day A w2: Front Squat -",
                "Day A w3: Front Squat -",
                "Day B w2: Back Squat 100",
            ],
            squatPlans);
    }

    /// <summary>
    /// Vežba sa svojom granicom serija (mrtvo dizanje) je donosi na mesto na koje dođe, i za propis nedelje, a kad ode, ode i
    /// granica. Kao glavno dizanje bloka snage (3-6) je nema; na 8-12 je i tamo ima.
    /// </summary>
    [Theory]
    [InlineData(Goal.Hypertrophy, 6, 3, 4, 4, 3)]
    [InlineData(Goal.Hypertrophy, 6, 5, 4, 4, 4)]
    [InlineData(Goal.Strength, 12, 5, 4, 4, 4)]
    [InlineData(Goal.Strength, 6, 5, null, 6, 5)]
    public async Task AnExerciseWithItsOwnSetLimit_BringsIt_AndTakesItAway(
        Goal goal, int baseRepRangeMax, int prescribedSets, int? expectedLimit, int expectedSets, int expectedPrescribed)
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.FollowTemplate);
        await using (var db = database.NewContext())
        {
            await db.Mesocycles.ExecuteUpdateAsync(set => set.SetProperty(item => item.Goal, goal));
            await db.Exercises
                .Where(exercise => exercise.Id == FrontSquat)
                .ExecuteUpdateAsync(set => set.SetProperty(exercise => exercise.MaxSets, 4));
            await db.ExercisePlans
                .Where(plan => plan.Id == block.WeekTwoSquat)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(plan => plan.PrescribedSets, prescribedSets)
                    .SetProperty(plan => plan.BaseRepRangeMax, baseRepRangeMax)
                    .SetProperty(plan => plan.TargetSets, 6));
        }

        Assert.Equal((expectedLimit, expectedSets, expectedPrescribed), await SwapAsync(FrontSquat));
        Assert.Equal((null, expectedSets, expectedPrescribed), await SwapAsync(BackSquat));

        async Task<(int? MaxSets, int TargetSets, int PrescribedSets)> SwapAsync(Guid exerciseId)
        {
            await using (var context = database.NewContext())
            {
                await Service(context).SubstituteAsync(database.UserId, block.WeekTwoSquat, exerciseId);
            }

            await using var read = database.NewContext();
            var plan = await read.ExercisePlans.SingleAsync(item => item.Id == block.WeekTwoSquat);
            return (plan.MaxSets, plan.TargetSets, plan.PrescribedSets);
        }
    }

    /// <summary>
    /// Zamena gleda unapred: trening istog dana u ranijoj nedelji, koji još čeka, ostaje sa
    /// vežbom koju je blok propisao. Vežbač ga može odraditi i kasnije, ali zamena je tražena
    /// od izabranog treninga.
    /// </summary>
    [Fact]
    public async Task AnEarlierPendingSession_KeepsItsExercise()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.FollowTemplate);

        await using (var context = database.NewContext())
        {
            await Service(context).SubstituteAsync(database.UserId, block.WeekThreeSquat, FrontSquat);
        }

        await using var read = database.NewContext();
        Assert.Equal(BackSquat, read.ExercisePlans.Single(plan => plan.Id == block.WeekTwoSquat).ExerciseId);
        Assert.Equal(FrontSquat, read.ExercisePlans.Single(plan => plan.Id == block.WeekThreeSquat).ExerciseId);
    }

    /// <summary>
    /// Preskočen trening je odgovor, a ne trening koji čeka (runda 12): ostaje sa vežbom koju
    /// je imao, i kad je kasniji od izabranog.
    /// </summary>
    [Fact]
    public async Task ASkippedLaterSession_KeepsItsExercise()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.FollowTemplate);

        await using (var context = database.NewContext())
        {
            var skipped = context.WorkoutSessions.Single(session =>
                session.ExercisePlans.Any(plan => plan.Id == block.WeekThreeSquat));
            skipped.Status = SessionStatus.Skipped;
            await context.SaveChangesAsync();
        }

        await using (var context = database.NewContext())
        {
            await Service(context).SubstituteAsync(database.UserId, block.WeekTwoSquat, FrontSquat);
        }

        await using var read = database.NewContext();
        Assert.Equal(BackSquat, read.ExercisePlans.Single(plan => plan.Id == block.WeekThreeSquat).ExerciseId);
    }

    [Fact]
    public async Task OnlyTheSameMuscleTypeAndRange_IsOffered_AndNotWhatTheSessionAlreadyHas()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.FollowTemplate);

        await using var context = database.NewContext();
        var alternatives = await Service(context).GetAlternativesAsync(database.UserId, block.WeekTwoSquat);

        // Split Squat ne podnosi opseg snage, Leg Curl je drugi mišić i već je u treningu.
        Assert.Equal(["Front Squat"], alternatives.Select(alternative => alternative.Name));
    }

    [Fact]
    public async Task AnExerciseWithALoggedSet_IsNotSwapped()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.FollowTemplate);

        await using var context = database.NewContext();
        var error = await Assert.ThrowsAsync<TrainingLogException>(() =>
            Service(context).SubstituteAsync(database.UserId, block.WeekOneSquat, FrontSquat));

        Assert.Equal(TrainingLogErrorType.Conflict, error.ErrorType);
    }

    [Fact]
    public async Task AnExerciseTheRuleRejects_IsNotAccepted()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.FollowTemplate);

        await using var context = database.NewContext();
        var error = await Assert.ThrowsAsync<TrainingLogException>(() =>
            Service(context).SubstituteAsync(database.UserId, block.WeekTwoSquat, SplitSquat));

        Assert.Equal(TrainingLogErrorType.Validation, error.ErrorType);
    }

    /// <summary>Tuđ plan ne postoji za ovog korisnika, a tuđa lična vežba nije ponuđena ni prihvaćena.</summary>
    [Fact]
    public async Task AnotherUsersPlanOrExercise_IsOutOfReach()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.FollowTemplate);
        var foreignSquat = Guid.NewGuid();

        await using (var db = database.NewContext())
        {
            var foreign = Exercise(foreignSquat, "Box Squat", ExerciseType.Compound, suitsLowReps: true, Quads);
            foreign.IsCustom = true;
            foreign.CreatedByUserId = Guid.NewGuid();
            db.Exercises.Add(foreign);
            await db.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        var service = Service(context);

        var notMine = await Assert.ThrowsAsync<TrainingLogException>(() =>
            service.SubstituteAsync(Guid.NewGuid(), block.WeekTwoSquat, FrontSquat));
        Assert.Equal(TrainingLogErrorType.NotFound, notMine.ErrorType);

        Assert.DoesNotContain(
            await service.GetAlternativesAsync(database.UserId, block.WeekTwoSquat),
            alternative => alternative.ExerciseId == foreignSquat);
        var foreignExercise = await Assert.ThrowsAsync<TrainingLogException>(() =>
            service.SubstituteAsync(database.UserId, block.WeekTwoSquat, foreignSquat));
        Assert.Equal(TrainingLogErrorType.Validation, foreignExercise.ErrorType);
    }

    // --- Zamena samo za ovaj trening (izveštaj o testiranju: sprava je danas zauzeta) ---

    private static readonly Guid PauseSquat = Guid.NewGuid();

    [Fact]
    public async Task ForThisSessionOnly_TheSwapStaysInThatSession_AndRemembersTheBlockExercise()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.TargetVolume);
        await StartAsync(database, block.WeekTwoSession);

        await using (var context = database.NewContext())
        {
            await Service(context).SubstituteAsync(database.UserId, block.WeekTwoSquat, FrontSquat, thisSessionOnly: true);
        }

        await using var read = database.NewContext();
        var today = read.ExercisePlans.Single(plan => plan.Id == block.WeekTwoSquat);
        Assert.Equal(FrontSquat, today.ExerciseId);
        Assert.Equal(BackSquat, today.ReplacedExerciseId);
        Assert.Equal(100m, today.ReplacedTargetWeightKg);
        Assert.Null(today.TargetWeightKg);

        var nextWeek = read.ExercisePlans.Single(plan => plan.Id == block.WeekThreeSquat);
        Assert.Equal(BackSquat, nextWeek.ExerciseId);
        Assert.Null(nextWeek.ReplacedExerciseId);
        Assert.Equal(100m, nextWeek.TargetWeightKg);
    }

    /// <summary>Dok je vežba danas zamenjena, ponuđena je i vežba bloka; zamena koju trening već ima nije.</summary>
    [Fact]
    public async Task AOneDaySwap_OffersTheBlockExerciseBack()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.FollowTemplate);
        await StartAsync(database, block.WeekTwoSession);
        await AddPauseSquatAsync(database);

        await using var context = database.NewContext();
        var service = Service(context);
        await service.SubstituteAsync(database.UserId, block.WeekTwoSquat, FrontSquat, thisSessionOnly: true);

        var alternatives = await service.GetAlternativesAsync(database.UserId, block.WeekTwoSquat);

        Assert.Equal(["Back Squat", "Pause Squat"], alternatives.Select(alternative => alternative.Name));
    }

    /// <summary>
    /// Arhivirana vežba se ne nudi i server je ne prima, ali vežba bloka može da se vrati na svoje mesto i kad je
    /// u međuvremenu arhivirana.
    /// </summary>
    [Fact]
    public async Task AnArchivedExercise_IsNotOffered_ExceptAsTheBlockExerciseComingBack()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.FollowTemplate);
        await StartAsync(database, block.WeekTwoSession);
        await AddPauseSquatAsync(database);
        await using (var context = database.NewContext())
        {
            await Service(context).SubstituteAsync(database.UserId, block.WeekTwoSquat, FrontSquat, thisSessionOnly: true);
            await context.Exercises
                .Where(exercise => exercise.Id == BackSquat || exercise.Id == PauseSquat)
                .ExecuteUpdateAsync(setters => setters.SetProperty(exercise => exercise.IsArchived, true));
        }

        await using var fresh = database.NewContext();
        var service = Service(fresh);
        var alternatives = await service.GetAlternativesAsync(database.UserId, block.WeekTwoSquat);
        Assert.Equal(["Back Squat"], alternatives.Select(alternative => alternative.Name));
        await Assert.ThrowsAsync<TrainingLogException>(
            () => service.SubstituteAsync(database.UserId, block.WeekTwoSquat, PauseSquat, thisSessionOnly: true));

        await service.SubstituteAsync(database.UserId, block.WeekTwoSquat, BackSquat, thisSessionOnly: true);
        Assert.Equal(BackSquat, fresh.ExercisePlans.AsNoTracking().Single(plan => plan.Id == block.WeekTwoSquat).ExerciseId);
    }

    [Fact]
    public async Task PickingTheBlockExerciseBack_UndoesTheSwap_WithTheLoadItHad()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.FollowTemplate);
        await StartAsync(database, block.WeekTwoSession);

        await using (var context = database.NewContext())
        {
            var service = Service(context);
            await service.SubstituteAsync(database.UserId, block.WeekTwoSquat, FrontSquat, thisSessionOnly: true);
            await service.SubstituteAsync(database.UserId, block.WeekTwoSquat, BackSquat, thisSessionOnly: true);
        }

        await using var read = database.NewContext();
        var today = read.ExercisePlans.Single(plan => plan.Id == block.WeekTwoSquat);
        Assert.Equal(BackSquat, today.ExerciseId);
        Assert.Equal(100m, today.TargetWeightKg);
        Assert.Null(today.ReplacedExerciseId);
        Assert.Null(today.ReplacedTargetWeightKg);
    }

    /// <summary>
    /// Povratak izabran kao „do kraja bloka“ je isti povratak: ostali treninzi vežbu bloka već imaju, pa im
    /// ne sme da se obriše težina koju je progresija upisala.
    /// </summary>
    [Fact]
    public async Task PickingTheBlockExerciseBack_ForTheRestOfTheBlock_LeavesTheOtherSessionsAlone()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.FollowTemplate);
        await StartAsync(database, block.WeekTwoSession);

        await using (var context = database.NewContext())
        {
            var service = Service(context);
            await service.SubstituteAsync(database.UserId, block.WeekTwoSquat, FrontSquat, thisSessionOnly: true);
            await service.SubstituteAsync(database.UserId, block.WeekTwoSquat, BackSquat);
        }

        await using var read = database.NewContext();
        Assert.Equal(100m, read.ExercisePlans.Single(plan => plan.Id == block.WeekTwoSquat).TargetWeightKg);
        Assert.Equal(100m, read.ExercisePlans.Single(plan => plan.Id == block.WeekThreeSquat).TargetWeightKg);
    }

    [Fact]
    public async Task ASecondOneDaySwap_KeepsTheBlockExercise_ItReplaced()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.FollowTemplate);
        await StartAsync(database, block.WeekTwoSession);
        await AddPauseSquatAsync(database);

        await using (var context = database.NewContext())
        {
            var service = Service(context);
            await service.SubstituteAsync(database.UserId, block.WeekTwoSquat, FrontSquat, thisSessionOnly: true);
            await service.SubstituteAsync(database.UserId, block.WeekTwoSquat, PauseSquat, thisSessionOnly: true);
        }

        await using var read = database.NewContext();
        var today = read.ExercisePlans.Single(plan => plan.Id == block.WeekTwoSquat);
        Assert.Equal(PauseSquat, today.ExerciseId);
        Assert.Equal(BackSquat, today.ReplacedExerciseId);
        Assert.Equal(100m, today.ReplacedTargetWeightKg);
    }

    /// <summary>
    /// Zamena do kraja bloka iz treninga u kome je vežba danas zamenjena traži mesto po vežbi bloka, pa
    /// stiže i do kasnijih treninga, a današnja zamena prestaje da bude zamena.
    /// </summary>
    [Fact]
    public async Task ASwapForTheRestOfTheBlock_FromAOneDaySwap_FindsTheSlotByTheBlockExercise()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.FollowTemplate);
        await StartAsync(database, block.WeekTwoSession);
        await AddPauseSquatAsync(database);

        await using (var context = database.NewContext())
        {
            var service = Service(context);
            await service.SubstituteAsync(database.UserId, block.WeekTwoSquat, FrontSquat, thisSessionOnly: true);
            await service.SubstituteAsync(database.UserId, block.WeekTwoSquat, PauseSquat);
        }

        await using var read = database.NewContext();
        var today = read.ExercisePlans.Single(plan => plan.Id == block.WeekTwoSquat);
        Assert.Equal(PauseSquat, today.ExerciseId);
        Assert.Null(today.ReplacedExerciseId);
        Assert.Equal(PauseSquat, read.ExercisePlans.Single(plan => plan.Id == block.WeekThreeSquat).ExerciseId);
    }

    /// <summary>Ekran treninga piše „danas umesto …“: trening nosi vežbu bloka koju je zamena zamenila.</summary>
    [Fact]
    public async Task TheWorkoutScreen_NamesTheBlockExercise_ThatTheSwapStandsInFor()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.FollowTemplate);
        await StartAsync(database, block.WeekTwoSession);

        await using (var context = database.NewContext())
        {
            await Service(context).SubstituteAsync(database.UserId, block.WeekTwoSquat, FrontSquat, thisSessionOnly: true);
        }

        await using var read = database.NewContext();
        var session = await SessionCompletionTests.NewService(read).GetByIdAsync(database.UserId, block.WeekTwoSession);
        var swapped = session!.ExercisePlans.Single(plan => plan.Id == block.WeekTwoSquat);
        Assert.Equal("Front Squat", swapped.ExerciseName);
        Assert.Equal(BackSquat, swapped.ReplacedExerciseId);
        Assert.Equal("Back Squat", swapped.ReplacedExerciseName);
        Assert.All(
            session.ExercisePlans.Where(plan => plan.Id != block.WeekTwoSquat),
            plan => Assert.Null(plan.ReplacedExerciseName));
    }

    /// <summary>
    /// Zamena samo za ovaj trening ide dok trening traje. Planiran trening prepisuju progresija, deload i nov
    /// maksimum, svi po vežbi plana, pa bi zamena u njemu ostala sa zastarelom težinom vežbe bloka.
    /// </summary>
    [Fact]
    public async Task AOneSessionSwap_IsRefused_BeforeTheWorkoutStarts()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.FollowTemplate);

        await using var context = database.NewContext();
        var error = await Assert.ThrowsAsync<TrainingLogException>(() =>
            Service(context).SubstituteAsync(database.UserId, block.WeekThreeSquat, FrontSquat, thisSessionOnly: true));

        Assert.Equal(TrainingLogErrorType.Conflict, error.ErrorType);
        Assert.Equal(BackSquat, context.ExercisePlans.Single(plan => plan.Id == block.WeekThreeSquat).ExerciseId);
    }

    /// <summary>
    /// Vežba bloka zamenjena danas na jednom mestu ne ulazi na drugo: povratak prvog mesta bi dao istu vežbu
    /// dvaput, a progresija bi za nju sledeće nedelje računala iz serija drugog mesta (pregled #185).
    /// </summary>
    [Fact]
    public async Task ABlockExerciseSwappedOutOnAnotherSlot_IsNotOffered()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.FollowTemplate);
        await AddPauseSquatAsync(database);
        await StartAsync(database, block.WeekTwoSession);
        Guid pauseSlot;

        await using (var db = database.NewContext())
        {
            var plan = Plan(PauseSquat, 3);
            plan.WorkoutSessionId = block.WeekTwoSession;
            db.ExercisePlans.Add(plan);
            await db.SaveChangesAsync();
            pauseSlot = plan.Id;
        }

        await using var context = database.NewContext();
        var service = Service(context);
        await service.SubstituteAsync(database.UserId, block.WeekTwoSquat, FrontSquat, thisSessionOnly: true);

        var alternatives = await service.GetAlternativesAsync(database.UserId, pauseSlot);
        Assert.DoesNotContain(alternatives, alternative => alternative.ExerciseId == BackSquat);
        var error = await Assert.ThrowsAsync<TrainingLogException>(() =>
            service.SubstituteAsync(database.UserId, pauseSlot, BackSquat, thisSessionOnly: true));
        Assert.Equal(TrainingLogErrorType.Validation, error.ErrorType);
    }

    /// <summary>
    /// Osnovna nedelja bloka se čita po vežbi bloka: zamena samo za jedan trening u njoj ne pomera cilj
    /// volumena ostalih nedelja (pregled #185). Box Squat pomaže zadnjoj loži, čučanj ne.
    /// </summary>
    [Fact]
    public async Task AOneSessionSwapInTheBaseWeek_DoesNotMoveTheVolumeTargetOfOtherWeeks()
    {
        using var database = new SqliteDatabase();
        var block = await SeedAsync(database, SetAllocation.TargetVolume);
        var boxSquat = Guid.NewGuid();
        var landmarks = new Dictionary<Guid, EffectiveLandmark>
        {
            [Hamstrings] = new EffectiveLandmark(6, 11, 16, 6, 11, 16, false, null)
        };

        await using (var db = database.NewContext())
        {
            var box = Exercise(boxSquat, "Box Squat", ExerciseType.Compound, suitsLowReps: true, Quads);
            box.Muscles.Add(new ExerciseMuscle { MuscleGroupId = Hamstrings, Contribution = 0.5m });
            db.Exercises.Add(box);
            await db.SaveChangesAsync();
        }

        async Task<decimal> WeekTwoHamstringTarget()
        {
            await using var context = database.NewContext();
            var weekTwo = context.WorkoutSessions.Single(session => session.Id == block.WeekTwoSession).TrainingWeekId;
            var targets = await new WeeklyVolumeTargetResolver(context)
                .ResolveAsync(database.UserId, weekTwo, landmarks, CancellationToken.None);
            return targets.ByMuscleGroupId[Hamstrings].TargetSets;
        }

        var before = await WeekTwoHamstringTarget();

        // Prva nedelja (osnovna, ravan blok) je imala čučanj zamenjen samo za taj trening.
        await using (var db = database.NewContext())
        {
            var squat = db.ExercisePlans.Single(plan => plan.Id == block.WeekOneSquat);
            squat.ReplacedExerciseId = BackSquat;
            squat.ExerciseId = boxSquat;
            await db.SaveChangesAsync();
        }

        Assert.Equal(before, await WeekTwoHamstringTarget());
    }

    private static async Task StartAsync(SqliteDatabase database, Guid sessionId)
    {
        await using var db = database.NewContext();
        db.WorkoutSessions.Single(session => session.Id == sessionId).Status = SessionStatus.InProgress;
        await db.SaveChangesAsync();
    }

    private static async Task AddPauseSquatAsync(SqliteDatabase database)
    {
        await using var db = database.NewContext();
        db.Exercises.Add(Exercise(PauseSquat, "Pause Squat", ExerciseType.Compound, suitsLowReps: true, Quads));
        await db.SaveChangesAsync();
    }

    private static ExerciseSubstitutionService Service(AppDbContext context)
    {
        var landmarks = new VolumeLandmarkService(context);
        return new ExerciseSubstitutionService(
            context,
            new WeeklySetPlanner(context, landmarks, new WeeklyVolumeTargetResolver(context)));
    }

    private static string Name(Guid exerciseId)
    {
        return exerciseId == BackSquat ? "Back Squat" : exerciseId == FrontSquat ? "Front Squat" : exerciseId.ToString();
    }

    private sealed record Block(Guid WeekOneSquat, Guid WeekTwoSquat, Guid WeekTwoSession, Guid WeekThreeSquat);

    /// <summary>
    /// Blok od tri nedelje, Day A: čučanj pa Leg Curl. Prva nedelja je odrađena (čučanj ima
    /// seriju), druga i treća čekaju. Day B druge nedelje ima isti čučanj i ne sme da se menja.
    /// </summary>
    private static async Task<Block> SeedAsync(SqliteDatabase database, SetAllocation allocation)
    {
        await using var db = database.NewContext();
        db.MuscleGroups.AddRange(
            new MuscleGroup { Id = Quads, Name = "Quads" },
            new MuscleGroup { Id = Hamstrings, Name = "Hamstrings" });
        db.VolumeLandmarks.AddRange(
            new VolumeLandmark { Id = Guid.NewGuid(), MuscleGroupId = Quads, Mev = 8, Mav = 14, Mrv = 20 },
            new VolumeLandmark { Id = Guid.NewGuid(), MuscleGroupId = Hamstrings, Mev = 6, Mav = 11, Mrv = 16 });
        db.Exercises.AddRange(
            Exercise(BackSquat, "Back Squat", ExerciseType.Compound, suitsLowReps: true, Quads),
            Exercise(FrontSquat, "Front Squat", ExerciseType.Compound, suitsLowReps: true, Quads),
            Exercise(SplitSquat, "Split Squat", ExerciseType.Compound, suitsLowReps: false, Quads),
            Exercise(LegCurl, "Leg Curl", ExerciseType.Isolation, suitsLowReps: true, Hamstrings));

        var mesocycle = new Mesocycle
        {
            Id = Guid.NewGuid(),
            UserId = database.UserId,
            Name = "Blok",
            Goal = Goal.Strength,
            ExperienceLevel = ExperienceLevel.Intermediate,
            SetAllocation = allocation,
            StartDate = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc),
            IsActive = true
        };

        Guid weekOneSquat = Guid.Empty, weekTwoSquat = Guid.Empty, weekTwoSession = Guid.Empty, weekThreeSquat = Guid.Empty;
        for (var weekNumber = 1; weekNumber <= 3; weekNumber++)
        {
            var week = new TrainingWeek { Id = Guid.NewGuid(), WeekNumber = weekNumber };
            mesocycle.Weeks.Add(week);

            var dayA = new WorkoutSession
            {
                Id = Guid.NewGuid(),
                DayLabel = "Day A",
                Status = weekNumber == 1 ? SessionStatus.Completed : SessionStatus.Planned
            };
            var squat = Plan(BackSquat, 1);
            dayA.ExercisePlans.Add(squat);
            dayA.ExercisePlans.Add(Plan(LegCurl, 2));
            week.Sessions.Add(dayA);

            if (weekNumber == 1)
            {
                squat.SetLogs.Add(new SetLog
                {
                    Id = Guid.NewGuid(),
                    SetNumber = 1,
                    WeightKg = 100m,
                    Reps = 5,
                    Rir = 2,
                    PerformedAt = DateTime.UtcNow
                });
                weekOneSquat = squat.Id;
            }

            if (weekNumber == 3)
            {
                weekThreeSquat = squat.Id;
            }

            if (weekNumber == 2)
            {
                weekTwoSquat = squat.Id;
                weekTwoSession = dayA.Id;
                var dayB = new WorkoutSession { Id = Guid.NewGuid(), DayLabel = "Day B", Status = SessionStatus.Planned };
                dayB.ExercisePlans.Add(Plan(BackSquat, 1));
                week.Sessions.Add(dayB);
            }
        }

        db.Mesocycles.Add(mesocycle);
        await db.SaveChangesAsync();
        return new Block(weekOneSquat, weekTwoSquat, weekTwoSession, weekThreeSquat);
    }

    private static Exercise Exercise(Guid id, string name, ExerciseType type, bool suitsLowReps, Guid primary)
    {
        return new Exercise
        {
            Id = id,
            Name = name,
            Type = type,
            Equipment = "Barbell",
            WeightStepKg = 2.5m,
            SuitsLowReps = suitsLowReps,
            Muscles = [new ExerciseMuscle { MuscleGroupId = primary, Contribution = 1.0m }]
        };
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
            RepRangeMin = 3,
            RepRangeMax = 6,
            BaseRepRangeMin = 3,
            BaseRepRangeMax = 6,
            TargetRir = 2,
            TargetWeightKg = 100m
        };
    }
}
