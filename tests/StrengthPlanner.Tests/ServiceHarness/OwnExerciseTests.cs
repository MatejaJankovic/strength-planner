using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.DTOs.Exercises;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Exercises;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>Izmena i arhiviranje sopstvene vežbe. Svaki poziv ide kroz svoj kontekst, kao zaseban zahtev.</summary>
public class OwnExerciseTests
{
    [Fact]
    public async Task Update_ReplacesNameEquipmentAndMuscles_AndKeepsTheRow()
    {
        using var database = new SqliteDatabase();
        await SeedMusclesAsync(database);
        var created = await CreateAsync(database, Request("Hak čučanj", "Barbell", ("Quads", 1m), ("Glutes", 0.5m)));

        // Kvadriceps ostaje sa drugim udelom, gluteus odlazi, zadnja loža dolazi.
        var returned = await UpdateAsync(
            database,
            created.Id,
            Request("Hack Squat", "Machine", ("Hamstrings", 1m), ("Quads", 0.5m)));
        var read = (await ReadAsync(database)).Single();

        foreach (var dto in new[] { returned, read })
        {
            Assert.Equal((created.Id, "Hack Squat", "Machine", true), (dto.Id, dto.Name, dto.Equipment, dto.IsCustom));
            Assert.Equal(EquipmentWeightStep.ForEquipment("Machine"), dto.WeightStepKg);
            Assert.Equal(
                [("Hamstrings", 1m), ("Quads", 0.5m)],
                dto.Muscles.Select(muscle => (muscle.MuscleGroup, muscle.Contribution)));
        }
    }

    [Fact]
    public async Task Update_AllowsTheOwnNameInAnotherCase_AndRefusesATakenOne()
    {
        using var database = new SqliteDatabase();
        await SeedMusclesAsync(database);
        var first = await CreateAsync(database, Request("Prva", "Cable", ("Quads", 1m)));
        await CreateAsync(database, Request("Druga", "Cable", ("Quads", 1m)));

        Assert.Equal("PRVA", (await UpdateAsync(database, first.Id, Request("PRVA", "Cable", ("Quads", 1m)))).Name);
        await RefusedAsync(
            TrainingLogErrorType.Conflict,
            () => UpdateAsync(database, first.Id, Request("druga", "Cable", ("Quads", 1m))));
    }

    [Theory]
    [InlineData("plan")]
    [InlineData("swap")]
    [InlineData("template")]
    public async Task TheTypeIsFixed_OnceTheExerciseIsPrescribed(string where)
    {
        using var database = new SqliteDatabase();
        await SeedMusclesAsync(database);
        var created = await CreateAsync(database, Request("Moja", "Cable", ("Quads", 1m)));
        var isolation = Request("Moja", "Cable", ("Quads", 1m));
        isolation.Type = "Isolation";

        // Dok nije nigde, pogrešan tip može da se ispravi.
        Assert.False((await ReadAsync(database)).Single().IsInUse);
        Assert.Equal("Isolation", (await UpdateAsync(database, created.Id, isolation)).Type);
        await UseAsync(database, created.Id, where);

        Assert.True((await ReadAsync(database)).Single(exercise => exercise.Id == created.Id).IsInUse);
        await RefusedAsync(
            TrainingLogErrorType.Validation,
            () => UpdateAsync(database, created.Id, Request("Moja", "Cable", ("Quads", 1m))));

        // Prelazak na vežbu bez tereta menja propis kao i tip; druga sprava ga ne menja.
        isolation.Equipment = "Bodyweight";
        await RefusedAsync(TrainingLogErrorType.Validation, () => UpdateAsync(database, created.Id, isolation));
        isolation.Equipment = "Machine";
        isolation.Name = "Nov naziv";
        var updated = await UpdateAsync(database, created.Id, isolation);
        Assert.Equal(("Nov naziv", "Machine", true), (updated.Name, updated.Equipment, updated.IsInUse));
    }

    [Fact]
    public async Task ChangingTheEquipment_KeepsAnOwnStep_UnlessItIsNowTheDefault()
    {
        using var database = new SqliteDatabase();
        await SeedMusclesAsync(database);
        var created = await CreateAsync(database, Request("Moja", "Barbell", ("Quads", 1m)));
        await using (var db = database.NewContext())
        {
            await new ExerciseService(db).SetWeightStepAsync(database.UserId, created.Id, 5m);
        }

        var cable = await UpdateAsync(database, created.Id, Request("Moja", "Dumbbell", ("Quads", 1m)));
        Assert.Equal((5m, true), (cable.WeightStepKg, cable.IsWeightStepOverridden));

        // Mašina podrazumevano ide po 5 kg, pa sopstveni korak više ne govori ništa.
        var machine = await UpdateAsync(database, created.Id, Request("Moja", "Machine", ("Quads", 1m)));
        Assert.Equal((5m, false), (machine.WeightStepKg, machine.IsWeightStepOverridden));
        Assert.False((await ReadAsync(database)).Single().IsWeightStepOverridden);
    }

    [Fact]
    public async Task Archiving_KeepsTheExerciseReadable_AndCanBeUndone()
    {
        using var database = new SqliteDatabase();
        await SeedMusclesAsync(database);
        var created = await CreateAsync(database, Request("Moja", "Cable", ("Quads", 1m)));

        Assert.True((await ArchiveAsync(database, created.Id, true)).IsArchived);
        Assert.True((await ReadAsync(database)).Single().IsArchived);
        Assert.False((await ArchiveAsync(database, created.Id, false)).IsArchived);
    }

    /// <summary>Sistemska vežba je zajednička, a tuđa se ne sme ni nazreti: obe odgovaraju isto.</summary>
    [Fact]
    public async Task OnlyTheOwnersExercise_CanBeChangedOrArchived()
    {
        using var database = new SqliteDatabase();
        await SeedMusclesAsync(database);
        var system = Guid.NewGuid();
        var foreign = Guid.NewGuid();
        await using (var db = database.NewContext())
        {
            db.Exercises.Add(new Exercise { Id = system, Name = "Sistemska", Equipment = "Cable" });
            db.Exercises.Add(new Exercise
            {
                Id = foreign, Name = "Tuđa", Equipment = "Cable", IsCustom = true, CreatedByUserId = database.AddUser()
            });
            await db.SaveChangesAsync();
        }

        foreach (var id in new[] { system, foreign, Guid.NewGuid() })
        {
            await RefusedAsync(
                TrainingLogErrorType.NotFound,
                () => UpdateAsync(database, id, Request("Nov", "Cable", ("Quads", 1m))));
            await RefusedAsync(TrainingLogErrorType.NotFound, () => ArchiveAsync(database, id, true));
        }
    }

    // ---- priprema ------------------------------------------------------------------------

    private static async Task UseAsync(SqliteDatabase database, Guid exerciseId, string where)
    {
        await using var db = database.NewContext();
        if (where == "template")
        {
            db.UserWorkoutTemplates.Add(new UserWorkoutTemplate
            {
                Id = Guid.NewGuid(),
                UserId = database.UserId,
                Name = "Šablon",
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
                                Id = Guid.NewGuid(), ExerciseId = exerciseId, Order = 1, Sets = 3, RepRangeMin = 8, RepRangeMax = 12
                            }
                        ]
                    }
                ]
            });
            await db.SaveChangesAsync();
            return;
        }

        var other = new Exercise { Id = Guid.NewGuid(), Name = "Druga", Equipment = "Cable" };
        db.Exercises.Add(other);
        db.Mesocycles.Add(new Mesocycle
        {
            Id = Guid.NewGuid(),
            UserId = database.UserId,
            Name = "Blok",
            DurationWeeks = 1,
            StartDate = new DateTime(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc),
            Weeks =
            [
                new TrainingWeek
                {
                    Id = Guid.NewGuid(),
                    WeekNumber = 1,
                    Sessions =
                    [
                        new WorkoutSession
                        {
                            Id = Guid.NewGuid(),
                            DayLabel = "A",
                            Date = new DateTime(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc),
                            ExercisePlans =
                            [
                                new ExercisePlan
                                {
                                    Id = Guid.NewGuid(),
                                    ExerciseId = where == "swap" ? other.Id : exerciseId,
                                    ReplacedExerciseId = where == "swap" ? exerciseId : null,
                                    Order = 1
                                }
                            ]
                        }
                    ]
                }
            ]
        });
        await db.SaveChangesAsync();
    }

    private static async Task SeedMusclesAsync(SqliteDatabase database)
    {
        await using var db = database.NewContext();
        foreach (var name in new[] { "Quads", "Glutes", "Hamstrings" })
        {
            db.MuscleGroups.Add(new MuscleGroup { Id = Guid.NewGuid(), Name = name });
        }

        await db.SaveChangesAsync();
    }

    private static CreateExerciseRequest Request(
        string name,
        string equipment,
        params (string Muscle, decimal Contribution)[] muscles)
    {
        return new CreateExerciseRequest
        {
            Name = name,
            Type = nameof(ExerciseType.Compound),
            Equipment = equipment,
            Muscles = muscles
                .Select(muscle => new MuscleContributionDto
                {
                    MuscleGroup = muscle.Muscle,
                    Contribution = muscle.Contribution
                })
                .ToList()
        };
    }

    private static async Task RefusedAsync(TrainingLogErrorType expected, Func<Task> act)
    {
        Assert.Equal(expected, (await Assert.ThrowsAsync<TrainingLogException>(act)).ErrorType);
    }

    private static async Task<ExerciseDto> CreateAsync(SqliteDatabase database, CreateExerciseRequest request)
    {
        await using var db = database.NewContext();
        return await new ExerciseService(db).CreateCustomAsync(database.UserId, request);
    }

    private static async Task<ExerciseDto> UpdateAsync(
        SqliteDatabase database,
        Guid exerciseId,
        CreateExerciseRequest request)
    {
        await using var db = database.NewContext();
        return await new ExerciseService(db).UpdateCustomAsync(database.UserId, exerciseId, request);
    }

    private static async Task<ExerciseDto> ArchiveAsync(SqliteDatabase database, Guid exerciseId, bool archived)
    {
        await using var db = database.NewContext();
        return await new ExerciseService(db).SetArchivedAsync(database.UserId, exerciseId, archived);
    }

    private static async Task<IReadOnlyList<ExerciseDto>> ReadAsync(SqliteDatabase database)
    {
        await using var db = database.NewContext();
        return (await new ExerciseService(db).GetAllAsync(database.UserId))
            .Where(exercise => exercise.IsCustom)
            .ToList();
    }
}
