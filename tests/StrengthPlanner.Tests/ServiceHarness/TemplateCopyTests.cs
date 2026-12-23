using System.Reflection;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StrengthPlanner.API.Controllers;
using StrengthPlanner.Application.DTOs.Mesocycles;
using StrengthPlanner.Application.Templates;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Analytics;
using StrengthPlanner.Infrastructure.Mesocycles;
using StrengthPlanner.Infrastructure.Persistence;
using StrengthPlanner.Infrastructure.Templates;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// „Kopiraj i izmeni": kopija ugrađenog šablona mora da propiše isto što i sam šablon. Poredi se ono što
/// generator zaista upiše, za ceo blok, a ne sama kopija: račun kopije i generator su dva mesta.
/// </summary>
public class TemplateCopyTests
{
    public static TheoryData<ExperienceLevel, Goal> LevelsAndGoals()
    {
        var data = new TheoryData<ExperienceLevel, Goal>();
        foreach (var level in Enum.GetValues<ExperienceLevel>())
        {
            foreach (var goal in Enum.GetValues<Goal>())
            {
                data.Add(level, goal);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(LevelsAndGoals))]
    public async Task ACopy_PrescribesTheSameBlock_AsTheBuiltInTemplate(ExperienceLevel level, Goal goal)
    {
        using var database = new SqliteDatabase();
        await SeedAsync(database, level);

        foreach (var template in WorkoutTemplateCatalog.GetAll())
        {
            var copyKey = await SaveCopyAsync(database, template.Key, goal);

            var original = await GenerateAsync(database, template.Key, goal);
            var copied = await GenerateAsync(database, copyKey, goal);

            Assert.NotEmpty(original);
            Assert.Equal(original, copied);
        }
    }

    /// <summary>Izostavljen cilj bi se vezao kao nula, a nula je snaga: kopija bi tiho nosila pogrešne brojeve.</summary>
    [Fact]
    public void TheGoalOfACopy_MustBeSent()
    {
        var goal = typeof(TemplatesController).GetMethod(nameof(TemplatesController.Copy))!
            .GetParameters()
            .Single(parameter => parameter.ParameterType == typeof(Goal));

        Assert.NotNull(goal.GetCustomAttribute<BindRequiredAttribute>());
    }

    [Fact]
    public async Task CopyingATemplateThatIsNotBuiltIn_GivesNothing()
    {
        using var database = new SqliteDatabase();
        await SeedAsync(database, ExperienceLevel.Intermediate);
        var own = await SaveCopyAsync(database, "upper-lower", Goal.Hypertrophy);

        await using var db = database.NewContext();
        var service = new TemplateService(db, new WorkoutTemplateResolver(db));

        Assert.Null(await service.CopyBuiltInAsync(database.UserId, "nema-ga", Goal.Hypertrophy));
        Assert.Null(await service.CopyBuiltInAsync(database.UserId, own, Goal.Hypertrophy));
    }

    private static async Task SeedAsync(SqliteDatabase database, ExperienceLevel level)
    {
        await using var services = new ServiceCollection()
            .AddScoped(_ => database.NewContext())
            .BuildServiceProvider();
        await DbSeeder.SeedAsync(services);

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

    /// <summary>Kopija se čuva servisom, pa prolazi i sva pravila koja važe za lični šablon.</summary>
    private static async Task<string> SaveCopyAsync(SqliteDatabase database, string key, Goal goal)
    {
        await using var db = database.NewContext();
        var copy = await new TemplateService(db, new WorkoutTemplateResolver(db))
            .CopyBuiltInAsync(database.UserId, key, goal);

        Assert.NotNull(copy);
        return (await new CustomTemplateService(db).CreateAsync(database.UserId, copy)).Key;
    }

    /// <summary>
    /// Linearan model i balansiranje, dakle ono što vežbač dobija kad ništa ne menja. Datum se ne poredi: raspored
    /// dana ugrađenog šablona se ne prenosi u lični.
    /// </summary>
    private static async Task<List<string>> GenerateAsync(SqliteDatabase database, string key, Goal goal)
    {
        Guid id;
        await using (var db = database.NewContext())
        {
            var generator = new MesocycleGenerator(
                db,
                new WeeklySetPlanner(db, new VolumeLandmarkService(db), new WeeklyVolumeTargetResolver(db)),
                new WorkoutTemplateResolver(db));

            id = (await generator.GenerateAsync(
                database.UserId,
                new GenerateMesocycleRequest
                {
                    Name = "Blok",
                    TemplateKey = key,
                    Goal = goal,
                    PeriodizationModel = goal == Goal.Maintenance
                        ? PeriodizationModel.Flat
                        : PeriodizationModel.LinearRising,
                    SetAllocation = SetAllocation.TargetVolume,
                    StartDate = new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc)
                })).Id;
        }

        await using var read = database.NewContext();
        return await read.ExercisePlans
            .Where(plan => plan.WorkoutSession.TrainingWeek.MesocycleId == id)
            .OrderBy(plan => plan.WorkoutSession.TrainingWeek.WeekNumber)
            .ThenBy(plan => plan.WorkoutSession.Date)
            .ThenBy(plan => plan.Order)
            .Select(plan => plan.WorkoutSession.TrainingWeek.WeekNumber + " " + plan.WorkoutSession.DayLabel + " "
                + plan.Order + " " + plan.Exercise.Name + ": " + plan.TargetSets + "/" + plan.PrescribedSets + " x "
                + plan.RepRangeMin + "-" + plan.RepRangeMax + " (" + plan.BaseRepRangeMin + "-" + plan.BaseRepRangeMax
                + ") RIR " + plan.TargetRir)
            .ToListAsync();
    }
}
