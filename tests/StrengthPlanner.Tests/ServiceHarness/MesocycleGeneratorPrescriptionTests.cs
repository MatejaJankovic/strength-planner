using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StrengthPlanner.Application.DTOs.Mesocycles;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Templates;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Analytics;
using StrengthPlanner.Infrastructure.Mesocycles;
using StrengthPlanner.Infrastructure.Persistence;
using StrengthPlanner.Infrastructure.Templates;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// Šta pravi generator, sa pravim katalogom vežbi i pravim šablonima. Račun propisa vežbe je u domenu
/// (<c>ExercisePrescriptions</c>) i testiran je tamo, ali ništa nije proveravalo da ga generator zove
/// sa pravim ulazima: izmereno, kad generator zaboravi tip vežbe, serije iz ličnog šablona ili nivo bloka,
/// 0 od 1627 testova pada. Isto što i kod <c>SetLogDto</c> (runda 9) i izolacije (runda 10): pravilo
/// postoji, a primena nigde nije pod proverom.
///
/// Brojevi ovde su upisani, a ne izračunati istom funkcijom koju proveravaju: test koji očekuje ono što kod
/// računa ne bi opazio da kod računa pogrešno.
/// </summary>
public class MesocycleGeneratorPrescriptionTests
{
    [Fact]
    public async Task TheRepRange_FollowsTheTypeOfTheExercise_InAStrengthBlock()
    {
        using var database = new SqliteDatabase();
        await SeedCatalogAsync(database);
        await SetLevelAsync(database, ExperienceLevel.Intermediate);

        var plans = await GenerateWeekOneAsync(database, "upper-lower", Goal.Strength);

        // Složena vežba koja podnosi nizak opseg 3-6, a izolacija i složena koja ga ne podnosi 8-12.
        Assert.All(plans, plan =>
        {
            var expected = plan.Type == ExerciseType.Compound && plan.SuitsLowReps ? (3, 6) : (8, 12);

            Assert.Equal(expected, (plan.BaseRepRangeMin, plan.BaseRepRangeMax));
            Assert.Equal(expected, (plan.RepRangeMin, plan.RepRangeMax));
        });

        // Da provera nije prazna: blok ima obe vrste vežbi.
        Assert.Contains(plans, plan => plan.Type == ExerciseType.Isolation);
        Assert.Contains(plans, plan => plan.Type == ExerciseType.Compound && plan.SuitsLowReps);
    }

    [Fact]
    public async Task TheRepRange_OfAHypertrophyBlock_IsTheSameForEveryExercise()
    {
        using var database = new SqliteDatabase();
        await SeedCatalogAsync(database);
        await SetLevelAsync(database, ExperienceLevel.Intermediate);

        var plans = await GenerateWeekOneAsync(database, "upper-lower", Goal.Hypertrophy);

        Assert.All(plans, plan => Assert.Equal((8, 12), (plan.BaseRepRangeMin, plan.BaseRepRangeMax)));
        Assert.All(plans, plan => Assert.Equal(1, plan.TargetRir));
    }

    [Theory]
    [InlineData(ExperienceLevel.Beginner, 3)]
    [InlineData(ExperienceLevel.Intermediate, 4)]
    [InlineData(ExperienceLevel.Advanced, 4)]
    public async Task TheStartingSets_FollowTheLevelOfTheLifter(ExperienceLevel level, int expectedSets)
    {
        using var database = new SqliteDatabase();
        await SeedCatalogAsync(database);
        await SetLevelAsync(database, level);

        var plans = await GenerateWeekOneAsync(database, "upper-lower", Goal.Hypertrophy);

        Assert.NotEmpty(plans);
        Assert.All(plans, plan =>
        {
            Assert.Equal(expectedSets, plan.PrescribedSets);
            Assert.Equal(expectedSets, plan.TargetSets);
        });
    }

    /// <summary>
    /// Početna težina zna koliko serija nedelja traži: benč sa maksimumom od 100 kg na 8-12 uz RIR 1 je 76,9, manje 2% za tri
    /// serije početnika (75,4), a 3% za četiri (74,6).
    /// </summary>
    [Theory]
    [InlineData(ExperienceLevel.Beginner, null, 75)]
    [InlineData(ExperienceLevel.Intermediate, null, 72.5)]
    // Zapis iz treninga nosi i vrednost za planiranje, i od nje se polazi: 103,1 za četiri serije je 76,9.
    [InlineData(ExperienceLevel.Intermediate, 103.1, 75)]
    public async Task TheStartingLoad_CountsTheSets(ExperienceLevel level, double? planningKg, decimal expectedKg)
    {
        using var database = new SqliteDatabase();
        await SeedCatalogAsync(database);
        await SetLevelAsync(database, level);
        await using (var db = database.NewContext())
        {
            db.OneRepMaxRecords.Add(new OneRepMaxRecord
            {
                Id = Guid.NewGuid(),
                UserId = database.UserId,
                ExerciseId = await db.Exercises.Where(item => item.Name == "Bench Press").Select(item => item.Id).SingleAsync(),
                ValueKg = 100m,
                PlanningKg = (decimal?)planningKg,
                Source = OneRepMaxSource.Manual,
                RecordedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        await GenerateWeekOneAsync(database, "upper-lower", Goal.Hypertrophy);

        await using var read = database.NewContext();
        Assert.Equal(expectedKg, await read.ExercisePlans
            .Where(plan => plan.Exercise.Name == "Bench Press" && plan.WorkoutSession.TrainingWeek.WeekNumber == 1)
            .Select(plan => plan.TargetWeightKg)
            .SingleAsync());
    }

    /// <summary>
    /// Lični šablon nosi svoje serije i opseg, i oni su propis prve nedelje: ne zamenjuju ih ni nivo ni
    /// cilj bloka.
    /// </summary>
    [Fact]
    public async Task ACustomTemplate_KeepsItsOwnSetsAndRepRanges()
    {
        using var database = new SqliteDatabase();
        await SeedCatalogAsync(database);
        await SetLevelAsync(database, ExperienceLevel.Intermediate);
        var templateKey = await AddCustomTemplateAsync(database);

        var plans = await GenerateWeekOneAsync(database, templateKey, Goal.Hypertrophy);

        var bench = plans.Single(plan => plan.Name == "Bench Press");
        var raise = plans.Single(plan => plan.Name == "Lateral Raise");

        Assert.Equal((6, 5, 5), (bench.PrescribedSets, bench.BaseRepRangeMin, bench.BaseRepRangeMax));
        Assert.Equal((5, 5), (bench.RepRangeMin, bench.RepRangeMax));
        Assert.Equal((2, 12, 15), (raise.PrescribedSets, raise.BaseRepRangeMin, raise.BaseRepRangeMax));
        Assert.Equal((12, 15), (raise.RepRangeMin, raise.RepRangeMax));
    }

    /// <summary>
    /// Ceo linearan blok snage naprednog vežbača, sa balansiranjem: slučaj zbog koga je granica uvedena. Peta nedelja je
    /// imala 120 serija i izolacije do 6. Zatečen blok nema svoju granicu, pa izolacija i dalje sme do 6.
    /// </summary>
    [Fact]
    public async Task AStrengthBlock_KeepsIsolationsAtFourSets_AndARunningBlockItsOldLimit()
    {
        using var database = new SqliteDatabase();
        await SeedCatalogAsync(database);
        await SetLevelAsync(database, ExperienceLevel.Advanced);
        await GenerateAsync(
            database, "upper-lower", Goal.Strength, PeriodizationModel.LinearRising, SetAllocation.TargetVolume);

        await using (var read = database.NewContext())
        {
            var plans = await read.ExercisePlans
                .Where(plan => !plan.WorkoutSession.TrainingWeek.IsDeload)
                .Select(plan => new { plan.Exercise.Type, plan.MaxSets, plan.TargetSets, plan.WorkoutSession.TrainingWeek.WeekNumber })
                .ToListAsync();
            var isolations = plans.Where(plan => plan.Type == ExerciseType.Isolation).ToList();

            Assert.All(isolations, plan => Assert.Equal(4, plan.MaxSets));
            Assert.Equal(4, isolations.Max(plan => plan.TargetSets));
            Assert.All(
                plans.Where(plan => plan.Type == ExerciseType.Compound),
                plan => Assert.Null(plan.MaxSets));
            Assert.Equal(96, plans.Where(plan => plan.WeekNumber == 5).Sum(plan => plan.TargetSets));
        }

        await using var db = database.NewContext();
        await db.ExercisePlans.ExecuteUpdateAsync(set => set.SetProperty(plan => plan.MaxSets, (int?)null));
        var blockId = await db.Mesocycles.Select(block => block.Id).SingleAsync();
        await new WeeklySetPlanner(db, new VolumeLandmarkService(db), new WeeklyVolumeTargetResolver(db))
            .RebalanceAsync(database.UserId, blockId, CancellationToken.None);
        await db.SaveChangesAsync();

        Assert.Equal(6, await db.ExercisePlans
            .Where(plan => plan.Exercise.Name == "Lateral Raise" && plan.WorkoutSession.TrainingWeek.WeekNumber == 5)
            .MaxAsync(plan => plan.TargetSets));
    }

    /// <summary>
    /// Mrtvo dizanje naprednog u hipertrofiji, sa balansiranjem: granica iz kataloga stiže do baze, do plana i do predloga.
    /// Na Full Body šablonu je bez nje išlo do 6 serija. Zatečena baza je dobija pri sledećem pokretanju, kao i ostala
    /// svojstva sistemske vežbe.
    /// </summary>
    [Fact]
    public async Task TheDeadlift_StaysAtFourSets_InAHypertrophyBlock()
    {
        using var database = new SqliteDatabase();
        await SeedCatalogAsync(database);
        await using (var old = database.NewContext())
        {
            await old.Exercises.ExecuteUpdateAsync(set => set.SetProperty(exercise => exercise.MaxSets, (int?)null));
        }

        await SeedCatalogAsync(database);
        await SetLevelAsync(database, ExperienceLevel.Advanced);
        await GenerateAsync(
            database, "full-body", Goal.Hypertrophy, PeriodizationModel.LinearRising, SetAllocation.TargetVolume);

        await using var read = database.NewContext();
        var compounds = await read.ExercisePlans
            .Where(plan => !plan.WorkoutSession.TrainingWeek.IsDeload && plan.Exercise.Type == ExerciseType.Compound)
            .Select(plan => new { plan.Exercise.Name, plan.MaxSets, plan.TargetSets })
            .ToListAsync();
        var deadlift = compounds.Where(plan => plan.Name == "Deadlift").ToList();

        Assert.Equal(5, deadlift.Count);
        Assert.All(deadlift, plan => Assert.Equal(4, plan.MaxSets));
        Assert.Equal(4, deadlift.Max(plan => plan.TargetSets));
        Assert.All(compounds.Where(plan => plan.Name != "Deadlift"), plan => Assert.Null(plan.MaxSets));
        Assert.Equal(6, compounds.Max(plan => plan.TargetSets));
    }

    // ---- priprema ------------------------------------------------------------------------

    private static async Task SeedCatalogAsync(SqliteDatabase database)
    {
        // Pravi seeder, pravi katalog: šabloni vežbe traže po nazivu.
        await using var services = new ServiceCollection()
            .AddScoped(_ => database.NewContext())
            .BuildServiceProvider();
        await DbSeeder.SeedAsync(services);
    }

    private static async Task SetLevelAsync(SqliteDatabase database, ExperienceLevel level)
    {
        await using var db = database.NewContext();
        db.Profiles.Add(new Profile
        {
            Id = Guid.NewGuid(),
            UserId = database.UserId,
            Age = 30,
            BodyweightKg = 80m,
            ExperienceLevel = level
        });
        await db.SaveChangesAsync();
    }

    private static async Task<string> AddCustomTemplateAsync(SqliteDatabase database)
    {
        await using var db = database.NewContext();
        var bench = await db.Exercises.SingleAsync(exercise => exercise.Name == "Bench Press");
        var raise = await db.Exercises.SingleAsync(exercise => exercise.Name == "Lateral Raise");

        var template = new UserWorkoutTemplate
        {
            Id = Guid.NewGuid(),
            UserId = database.UserId,
            Name = "Moj šablon",
            CreatedAt = DateTime.UtcNow,
            Days =
            [
                new UserWorkoutTemplateDay
                {
                    Id = Guid.NewGuid(),
                    Name = "Dan 1",
                    Order = 1,
                    Exercises =
                    [
                        new UserWorkoutTemplateExercise
                        {
                            Id = Guid.NewGuid(), ExerciseId = bench.Id, Order = 1, Sets = 6, RepRangeMin = 5, RepRangeMax = 5
                        },
                        new UserWorkoutTemplateExercise
                        {
                            Id = Guid.NewGuid(), ExerciseId = raise.Id, Order = 2, Sets = 2, RepRangeMin = 12, RepRangeMax = 15
                        }
                    ]
                }
            ]
        };
        db.UserWorkoutTemplates.Add(template);
        await db.SaveChangesAsync();

        return CustomTemplateKey.For(template.Id);
    }

    /// <summary>
    /// Generiše blok pravim generatorom i vraća planove prve nedelje. Ravan model, pa prva nedelja nosi
    /// propis bez pomeraja, a „prati moj šablon" ne dira broj serija balansiranjem.
    /// </summary>
    private static async Task<List<PlanRow>> GenerateWeekOneAsync(SqliteDatabase database, string templateKey, Goal goal)
    {
        await GenerateAsync(database, templateKey, goal, PeriodizationModel.Flat, SetAllocation.FollowTemplate);

        await using var read = database.NewContext();
        return await read.ExercisePlans
            .Where(plan => plan.WorkoutSession.TrainingWeek.WeekNumber == 1)
            .Select(plan => new PlanRow(
                plan.Exercise.Name,
                plan.Exercise.Type,
                plan.Exercise.SuitsLowReps,
                plan.PrescribedSets,
                plan.TargetSets,
                plan.RepRangeMin,
                plan.RepRangeMax,
                plan.BaseRepRangeMin,
                plan.BaseRepRangeMax,
                plan.TargetRir))
            .ToListAsync();
    }

    private static async Task GenerateAsync(
        SqliteDatabase database, string templateKey, Goal goal, PeriodizationModel model, SetAllocation allocation)
    {
        await using var db = database.NewContext();
        var generator = new MesocycleGenerator(
            db,
            new WeeklySetPlanner(db, new VolumeLandmarkService(db), new WeeklyVolumeTargetResolver(db)),
            new WorkoutTemplateResolver(db));

        await generator.GenerateAsync(
            database.UserId,
            new GenerateMesocycleRequest
            {
                Name = "Blok",
                TemplateKey = templateKey,
                Goal = goal,
                PeriodizationModel = model,
                SetAllocation = allocation,
                StartDate = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc)
            });
    }

    /// <summary>
    /// Ugrađen šablon nad bazom bez njegovih vežbi je kvar, a ne greška korisnika. Izvorni izuzetak mora
    /// da ostane unutra: po njemu API zna da ga zabeleži kao grešku.
    /// </summary>
    [Fact]
    public async Task ATemplateWhoseExercisesAreMissing_KeepsTheFaultInside()
    {
        using var database = new SqliteDatabase();
        await using var db = database.NewContext();
        var generator = new MesocycleGenerator(
            db,
            new WeeklySetPlanner(db, new VolumeLandmarkService(db), new WeeklyVolumeTargetResolver(db)),
            new WorkoutTemplateResolver(db));

        var error = await Assert.ThrowsAsync<MesocycleGenerationException>(() => generator.GenerateAsync(
            database.UserId,
            new GenerateMesocycleRequest
            {
                Name = "Blok",
                TemplateKey = WorkoutTemplateCatalog.GetAll()[0].Key,
                Goal = Goal.Hypertrophy,
                SetAllocation = SetAllocation.TargetVolume,
                StartDate = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc)
            }));

        Assert.IsType<MissingTemplateExercisesException>(error.InnerException);
    }

    private sealed record PlanRow(
        string Name,
        ExerciseType Type,
        bool SuitsLowReps,
        int PrescribedSets,
        int TargetSets,
        int RepRangeMin,
        int RepRangeMax,
        int BaseRepRangeMin,
        int BaseRepRangeMax,
        int TargetRir);
}
