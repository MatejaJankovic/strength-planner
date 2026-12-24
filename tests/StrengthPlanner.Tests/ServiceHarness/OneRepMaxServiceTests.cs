using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.OneRepMax;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// Ekran treninga i ekran maksimuma kažu koliko je maksimum star samo ako servis postavi
/// oznaku. Pravilo u domenu (<c>OneRepMaxBaseline.IsOutsideLookback</c>) ima svoje testove, ali
/// je red u <c>GetCurrentAsync</c> koji ga poziva mogao da se obriše uz ceo paket zelen (#99).
/// </summary>
public class OneRepMaxServiceTests
{
    [Fact]
    public async Task AMaximumOlderThanTheWindow_IsReportedAsOutsideIt()
    {
        using var database = new SqliteDatabase();
        var row = database.AddExercise("Barbell Row");
        var bench = database.AddExercise("Bench Press");

        await using (var db = database.NewContext())
        {
            db.OneRepMaxRecords.Add(Record(database.UserId, row, 100m, daysAgo: 70));
            db.OneRepMaxRecords.Add(Record(database.UserId, bench, 120m, daysAgo: 10));
            await db.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        var current = await new OneRepMaxService(context).GetCurrentAsync(database.UserId);

        Assert.True(current.Single(dto => dto.ExerciseId == row).IsOutsideLookback);
        Assert.False(current.Single(dto => dto.ExerciseId == bench).IsOutsideLookback);
    }

    /// <summary>
    /// Drži izbor prozora, a ne red iz #99: prolazi i bez njega, jer je tada oznaka uvek false.
    /// </summary>
    [Fact]
    public async Task AFreshTestSet_TakesTheOldMaximumOutOfTheNotice()
    {
        using var database = new SqliteDatabase();
        var row = database.AddExercise("Barbell Row");

        await using (var db = database.NewContext())
        {
            db.OneRepMaxRecords.Add(Record(database.UserId, row, 100m, daysAgo: 70));
            await db.SaveChangesAsync();
        }

        await using (var db = database.NewContext())
        {
            await new OneRepMaxService(db).AddFromSetAsync(
                database.UserId,
                new() { ExerciseId = row, WeightKg = 55m, Reps = 5, Rir = 1 });
        }

        await using var context = database.NewContext();
        var current = await new OneRepMaxService(context).GetCurrentAsync(database.UserId);

        Assert.False(current.Single().IsOutsideLookback);
    }

    /// <summary>
    /// G2: procena iz test-serije se upisuje sa dve decimale, kao i ona sa završenog treninga.
    /// 40 kg x 7 čita 49.333; test sklop (SQLite) bi bez zaokruživanja upisao baš to.
    /// </summary>
    [Fact]
    public async Task ATestSetEstimate_IsStoredAtRecordPrecision()
    {
        using var database = new SqliteDatabase();
        var curl = database.AddExercise("Seated Leg Curl", ExerciseType.Isolation, "Machine");

        await using (var db = database.NewContext())
        {
            var saved = await new OneRepMaxService(db).AddFromSetAsync(
                database.UserId,
                new() { ExerciseId = curl, WeightKg = 40m, Reps = 7, Rir = 0 });
            Assert.Equal(49.33m, saved.ValueKg);
        }

        await using var context = database.NewContext();
        Assert.Equal(49.33m, context.OneRepMaxRecords.Single().ValueKg);
    }

    /// <summary>
    /// Pregled #176: ista serija sa telesnom masom mora da da istu procenu iz test-serije i iz
    /// upisane serije. Upisana serija čuva deo tela zaokružen na dve decimale
    /// (<see cref="BodyweightLoad.PortionKg"/>); test-serija je računala sa neokrugljenim. Pri
    /// 70.5 kg i udelu 0.85 deo je 59.925: test-serija 0 x 2 je davala 63.92, a ista serija na
    /// treningu 63.93, pa bi je trening proglasio rekordom.
    /// </summary>
    [Fact]
    public async Task ABodyweightTestSet_IsEstimatedFromTheSamePortionALoggedSetStores()
    {
        using var database = new SqliteDatabase();
        var splitSquat = database.AddExercise("Split Squat");
        await using (var db = database.NewContext())
        {
            db.Exercises.Single(exercise => exercise.Id == splitSquat).BodyweightShare = 0.85m;
            db.Profiles.Add(new Profile
            {
                Id = Guid.NewGuid(),
                UserId = database.UserId,
                Age = 30,
                BodyweightKg = 70.5m,
                ExperienceLevel = ExperienceLevel.Intermediate
            });
            await db.SaveChangesAsync();
        }

        decimal fromTestSet;
        await using (var db = database.NewContext())
        {
            fromTestSet = (await new OneRepMaxService(db).AddFromSetAsync(
                database.UserId,
                new() { ExerciseId = splitSquat, WeightKg = 0m, Reps = 2, Rir = 0 })).ValueKg;
        }

        var loggedPortion = BodyweightLoad.PortionKg(70.5m, 0.85m);
        var fromLoggedSet = PersonalRecord.AsStored(new E1RmCalculator().EstimateOneRepMax(loggedPortion, 2));

        Assert.Equal(59.93m, loggedPortion);
        Assert.Equal(fromLoggedSet, fromTestSet);
        Assert.False(PersonalRecord.IsNew(fromLoggedSet, fromTestSet));
    }

    /// <summary>
    /// Ekran pokazuje zapis od koga plan polazi, sa procenom najbolje serije: 128 je za planiranje iznad 130, ali piše 128.
    /// </summary>
    [Fact]
    public async Task TheCurrentMaximum_IsTheRecordThePlanStartsFrom_WithItsShownValue()
    {
        using var database = new SqliteDatabase();
        var bench = database.AddExercise("Bench Press");
        await using (var db = database.NewContext())
        {
            var planned = Record(database.UserId, bench, 128m, daysAgo: 3);
            planned.PlanningKg = 132m;
            db.OneRepMaxRecords.AddRange(planned, Record(database.UserId, bench, 130m, daysAgo: 5));
            await db.SaveChangesAsync();
        }

        await using var read = database.NewContext();
        var current = Assert.Single(await new OneRepMaxService(read).GetCurrentAsync(database.UserId));

        Assert.Equal(128m, current.ValueKg);
    }

    /// <summary>
    /// Trening po planu zadržava uneti maksimum za planiranje, pa oba zapisa nose 130. Ekran i dalje pokazuje unetih 130, a ne
    /// procenu tog treninga.
    /// </summary>
    [Fact]
    public async Task AWorkoutDoneAsPlanned_DoesNotLowerTheMaximumOnTheScreen()
    {
        using var database = new SqliteDatabase();
        var bench = database.AddExercise("Bench Press");
        await using (var db = database.NewContext())
        {
            var typed = Record(database.UserId, bench, 130m, daysAgo: 5);
            typed.Source = OneRepMaxSource.Manual;
            var asPlanned = Record(database.UserId, bench, 126.75m, daysAgo: 3);
            asPlanned.PlanningKg = 130m;
            db.OneRepMaxRecords.AddRange(typed, asPlanned);
            await db.SaveChangesAsync();
        }

        await using var read = database.NewContext();
        var current = Assert.Single(await new OneRepMaxService(read).GetCurrentAsync(database.UserId));

        Assert.Equal((130m, "Manual"), (current.ValueKg, current.Source));
    }

    private static OneRepMaxRecord Record(Guid userId, Guid exerciseId, decimal valueKg, int daysAgo)
    {
        return new OneRepMaxRecord
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ExerciseId = exerciseId,
            ValueKg = valueKg,
            Source = OneRepMaxSource.Estimated,
            RecordedAt = DateTime.UtcNow.AddDays(-daysAgo)
        };
    }
}
