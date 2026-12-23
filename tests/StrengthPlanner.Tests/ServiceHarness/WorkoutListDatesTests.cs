using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Mesocycles;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// Lista treninga piše dan. Za odrađen trening to mora da bude dan kad je odrađen, a ne onaj koji mu je plan dao.
/// </summary>
public class WorkoutListDatesTests
{
    private static readonly DateTime Planned = new(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task ACompletedWorkout_SaysWhenItWasDone_AndTheOthersDoNot()
    {
        using var database = new SqliteDatabase();
        var bench = database.AddExercise("Bench Press");
        await using (var db = database.NewContext())
        {
            db.Mesocycles.Add(new Mesocycle
            {
                Id = Guid.NewGuid(),
                UserId = database.UserId,
                Name = "Blok",
                StartDate = Planned,
                IsActive = true,
                Weeks =
                [
                    new TrainingWeek
                    {
                        Id = Guid.NewGuid(),
                        WeekNumber = 1,
                        Sessions =
                        [
                            // „Završi“ je stisnuto dan posle poslednje serije: važi dan serije.
                            Workout("A", SessionStatus.Completed, bench, completedAt: Planned.AddDays(3)),
                            // Završen pre nego što se vreme završetka beležilo: govori poslednja serija.
                            Workout("B", SessionStatus.Completed, bench, completedAt: null),
                            Workout("C", SessionStatus.InProgress, bench, completedAt: null),
                            Workout("D", SessionStatus.Skipped, bench, completedAt: null)
                        ]
                    }
                ]
            });
            await db.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        var plan = await new MesocycleService(context).GetActiveAsync(database.UserId, CancellationToken.None);

        var sessions = plan.Weeks.Single().Sessions;
        Assert.Equal(["A", "B", "C", "D"], sessions.Select(session => session.DayLabel));
        Assert.Equal([Planned.AddDays(2), Planned.AddDays(2), null, null], sessions.Select(session => session.DoneAt));
        Assert.All(sessions, session => Assert.Equal(Planned, session.Date));
    }

    private static WorkoutSession Workout(string label, SessionStatus status, Guid exerciseId, DateTime? completedAt)
    {
        return new WorkoutSession
        {
            Id = Guid.NewGuid(),
            DayLabel = label,
            Date = Planned,
            Status = status,
            CompletedAt = completedAt,
            ExercisePlans =
            [
                new ExercisePlan
                {
                    Id = Guid.NewGuid(),
                    ExerciseId = exerciseId,
                    Order = 1,
                    TargetSets = 2,
                    RepRangeMin = 8,
                    RepRangeMax = 12,
                    SetLogs = [Set(1, Planned.AddDays(1)), Set(2, Planned.AddDays(2))]
                }
            ]
        };
    }

    private static SetLog Set(int number, DateTime at)
    {
        return new SetLog { Id = Guid.NewGuid(), SetNumber = number, WeightKg = 100m, Reps = 8, Rir = 1, PerformedAt = at };
    }
}
