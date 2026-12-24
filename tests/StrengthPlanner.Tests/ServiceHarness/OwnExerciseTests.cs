using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.DTOs.Exercises;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Analytics;
using StrengthPlanner.Infrastructure.Exercises;
using StrengthPlanner.Infrastructure.Mesocycles;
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
            await Service(db).SetWeightStepAsync(database.UserId, created.Id, 5m);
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

    /// <summary>
    /// Vežba iz bloka dobija drugi mišić: nedelja se ponovo balansira odmah, kao posle zamene vežbe, a ne tek uz
    /// sledeći završen trening. Blok koji prati šablon ostaje kakav jeste.
    /// </summary>
    [Theory]
    [InlineData(SetAllocation.TargetVolume, true)]
    [InlineData(SetAllocation.FollowTemplate, false)]
    public async Task ChangingTheMuscles_RebalancesTheWaitingWorkouts(SetAllocation allocation, bool rebalances)
    {
        using var database = new SqliteDatabase();
        await SeedMusclesAsync(database);
        var own = await CreateAsync(database, Request("Moja", "Cable", ("Quads", 1m)));
        await UseAsync(database, own.Id, "plan");
        await using (var db = database.NewContext())
        {
            foreach (var muscle in db.MuscleGroups.ToList())
            {
                db.VolumeLandmarks.Add(new VolumeLandmark
                {
                    Id = Guid.NewGuid(), MuscleGroupId = muscle.Id, Mev = 2, Mav = muscle.Name == "Quads" ? 3 : 6, Mrv = 12
                });
            }

            var block = db.Mesocycles.Single();
            block.IsActive = true;
            block.Goal = Goal.Hypertrophy;
            block.SetAllocation = allocation;
            var plan = db.ExercisePlans.Single();
            (plan.TargetSets, plan.PrescribedSets, plan.RepRangeMin, plan.RepRangeMax, plan.TargetRir) = (3, 3, 8, 12, 2);
            await db.SaveChangesAsync();
        }

        await UpdateAsync(database, own.Id, Request("Moja", "Machine", ("Quads", 1m)));
        Assert.Equal(3, await SetsAsync());

        await UpdateAsync(database, own.Id, Request("Moja", "Machine", ("Hamstrings", 1m)));
        Assert.Equal(rebalances, await SetsAsync() > 3);

        async Task<int> SetsAsync()
        {
            await using var db = database.NewContext();
            return (await db.ExercisePlans.SingleAsync()).TargetSets;
        }
    }

    /// <summary>
    /// Vežba je odrađena, a u treninzima koji čekaju je nema. Kad njene serije pređu na drugi mišić, preostali trening
    /// mora da nadoknadi mišić koji ih je izgubio.
    /// </summary>
    [Fact]
    public async Task ChangingTheMusclesOfADoneExercise_RebalancesTheRestOfTheWeek()
    {
        using var database = new SqliteDatabase();
        await SeedMusclesAsync(database);
        var own = await CreateAsync(database, Request("Moja", "Cable", ("Quads", 1m)));
        var waiting = await CreateAsync(database, Request("Čeka", "Cable", ("Quads", 1m)));
        await UseAsync(database, own.Id, "plan");
        await using (var db = database.NewContext())
        {
            foreach (var muscle in db.MuscleGroups.ToList())
            {
                db.VolumeLandmarks.Add(new VolumeLandmark
                {
                    Id = Guid.NewGuid(), MuscleGroupId = muscle.Id, Mev = 2, Mav = 6, Mrv = 12
                });
            }

            var block = db.Mesocycles.Single();
            (block.IsActive, block.Goal, block.SetAllocation) = (true, Goal.Hypertrophy, SetAllocation.TargetVolume);
            var done = db.ExercisePlans.Single();
            var session = db.WorkoutSessions.Single();
            session.Status = SessionStatus.Completed;
            (done.TargetSets, done.PrescribedSets, done.RepRangeMin, done.RepRangeMax, done.TargetRir) = (3, 3, 8, 12, 2);
            for (var set = 1; set <= 3; set++)
            {
                db.SetLogs.Add(new SetLog
                {
                    Id = Guid.NewGuid(), ExercisePlanId = done.Id, SetNumber = set, WeightKg = 50, Reps = 10, Rir = 2,
                    PerformedAt = session.Date!.Value
                });
            }

            db.WorkoutSessions.Add(new WorkoutSession
            {
                Id = Guid.NewGuid(),
                TrainingWeekId = session.TrainingWeekId,
                DayLabel = "B",
                Date = session.Date!.Value.AddDays(2),
                ExercisePlans =
                [
                    new ExercisePlan
                    {
                        Id = Guid.NewGuid(), ExerciseId = waiting.Id, Order = 1, TargetSets = 3, PrescribedSets = 3,
                        RepRangeMin = 8, RepRangeMax = 12, TargetRir = 2
                    }
                ]
            });
            await db.SaveChangesAsync();
        }

        await UpdateAsync(database, own.Id, Request("Moja", "Cable", ("Hamstrings", 1m)));

        await using var check = database.NewContext();
        Assert.True((await check.ExercisePlans.SingleAsync(plan => plan.ExerciseId == waiting.Id)).TargetSets > 3);
        Assert.Equal(3, (await check.ExercisePlans.SingleAsync(plan => plan.ExerciseId == own.Id)).TargetSets);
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
                                    Order = 1,
                                    RepRangeMin = 8,
                                    RepRangeMax = 12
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

    private static ExerciseService Service(AppDbContext db) => new(
        db,
        new WeeklySetPlanner(db, new VolumeLandmarkService(db), new WeeklyVolumeTargetResolver(db)));

    private static async Task<ExerciseDto> CreateAsync(SqliteDatabase database, CreateExerciseRequest request)
    {
        await using var db = database.NewContext();
        return await Service(db).CreateCustomAsync(database.UserId, request);
    }

    private static async Task<ExerciseDto> UpdateAsync(
        SqliteDatabase database,
        Guid exerciseId,
        CreateExerciseRequest request)
    {
        await using var db = database.NewContext();
        return await Service(db).UpdateCustomAsync(database.UserId, exerciseId, request);
    }

    private static async Task<ExerciseDto> ArchiveAsync(SqliteDatabase database, Guid exerciseId, bool archived)
    {
        await using var db = database.NewContext();
        return await Service(db).SetArchivedAsync(database.UserId, exerciseId, archived);
    }

    private static async Task<IReadOnlyList<ExerciseDto>> ReadAsync(SqliteDatabase database)
    {
        await using var db = database.NewContext();
        return (await Service(db).GetAllAsync(database.UserId))
            .Where(exercise => exercise.IsCustom)
            .ToList();
    }
}
