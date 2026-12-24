using System.Security.Cryptography;
using System.Text;
using StrengthPlanner.Application.Templates;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;

namespace StrengthPlanner.Tests;

/// <summary>
/// Jedna nedelja ugrađenog šablona, sastavljena istim domenskim pozivima kojima je sastavljaju
/// generator i balansiranje serija — bez baze.
///
/// Postoji zato što katalog-testovi dugo nisu videli balansiranje: sabirali su propis, a
/// korisnik dobija ono što alokator od propisa napravi. Ono što treba izmeriti na predlogu
/// (koliko serija jedan mišić dobije u jednom treningu) na propisu ne postoji.
/// </summary>
internal static class TemplateWeekSimulation
{
    public static Guid MuscleId(string muscle)
    {
        return new Guid(MD5.HashData(Encoding.UTF8.GetBytes(muscle)));
    }

    /// <summary>
    /// Ciljevi blokova koji nešto grade. Zapisani spiskovi izuzetaka u testovima katalog-a (ispod MEV-a,
    /// iznad MRV-a, po treningu) opisuju njih; blok održavanja cilja MEV pa se ne meri istim merilom i ima
    /// svoju nedelju, <see cref="EveryMaintenanceWeek"/>.
    /// </summary>
    public static readonly Goal[] GrowthGoals = [Goal.Strength, Goal.Hypertrophy];

    /// <summary>Svaka trenažna nedelja svakog ugrađenog šablona, na svakom nivou, cilju rasta i modelu.</summary>
    public static IEnumerable<SimulatedWeek> EveryTrainingWeek()
    {
        foreach (var template in WorkoutTemplateCatalog.GetAll())
        foreach (var level in Enum.GetValues<ExperienceLevel>())
        foreach (var goal in GrowthGoals)
        foreach (var model in Enum.GetValues<PeriodizationModel>())
        {
            for (var weekNumber = 1; weekNumber <= Periodization.DurationWeeks(model); weekNumber++)
            {
                if (!IsDeload(model, weekNumber))
                {
                    yield return Build(template, level, goal, model, weekNumber);
                }
            }
        }
    }

    /// <summary>
    /// Trenažna nedelja bloka održavanja svakog ugrađenog šablona na svakom nivou. Blok održavanja je uvek
    /// ravan (<see cref="Periodization.ModelFor"/>), pa su sve njegove trenažne nedelje iste i dovoljna je jedna.
    /// </summary>
    public static IEnumerable<SimulatedWeek> EveryMaintenanceWeek()
    {
        foreach (var template in WorkoutTemplateCatalog.GetAll())
        foreach (var level in Enum.GetValues<ExperienceLevel>())
        {
            yield return Build(template, level, Goal.Maintenance, PeriodizationModel.Flat, 1);
        }
    }

    public static SimulatedWeek Build(
        WorkoutTemplate template,
        ExperienceLevel level,
        Goal goal,
        PeriodizationModel model,
        int weekNumber)
    {
        var exerciseNames = new Dictionary<Guid, string>();
        var slots = Slots(template, level, goal, model, weekNumber, exerciseNames);
        var prescribed = PrescribedVolume(slots);

        // Isto kao WeeklyVolumeTargetResolver: odnos prema osnovnoj nedelji bloka.
        var baseVolume = PrescribedVolume(Slots(template, level, goal, model, Periodization.BaseWeekNumber(model)));

        var targets = ExerciseCatalog.VolumeLandmarks
            .Where(seed => prescribed.ContainsKey(MuscleId(seed.Muscle)))
            .Select(seed =>
            {
                var band = ExperienceProgramming.ScaleLandmarks(
                    new VolumeLandmarkValues(seed.Mev, seed.Mav, seed.Mrv),
                    level);
                var muscleGroupId = MuscleId(seed.Muscle);

                return new MuscleVolumeTarget(
                    muscleGroupId,
                    WeeklyVolumeTarget.ForWeek(
                        goal,
                        band,
                        prescribed[muscleGroupId],
                        baseVolume.GetValueOrDefault(muscleGroupId)),
                    band.Mrv);
            })
            .ToList();

        return new SimulatedWeek(
            $"{template.Key} {level} {goal} {model} w{weekNumber}",
            template,
            level,
            goal,
            slots,
            targets,
            WeeklySetAllocation.Allocate(slots, targets),
            exerciseNames);
    }

    private static List<ExerciseSetSlot> Slots(
        WorkoutTemplate template,
        ExperienceLevel level,
        Goal goal,
        PeriodizationModel model,
        int weekNumber,
        IDictionary<Guid, string>? namesBySlot = null)
    {
        var slots = new List<ExerciseSetSlot>();

        for (var dayIndex = 0; dayIndex < template.Days.Count; dayIndex++)
        {
            var exerciseNames = SessionComposition.MainLiftsFirst(
                SessionComposition.ForLevel(
                    template.Days[dayIndex].Exercises,
                    ExerciseCatalog.IsCompound,
                    level),
                name => ExerciseCatalog.Find(name) is { } seed
                        && GoalPrescriptions.IsStrengthLift(goal, seed.Type, seed.SuitsLowReps));

            for (var exerciseIndex = 0; exerciseIndex < exerciseNames.Count; exerciseIndex++)
            {
                var exercise = ExerciseCatalog.Find(exerciseNames[exerciseIndex])!;
                var prescribed = ExercisePrescriptions.For(
                    goal, exercise.Type, exercise.SuitsLowReps, exercise.MaxSets, model, level, weekNumber);

                var slotId = new Guid(dayIndex + 1, (short)(exerciseIndex + 1), 0, new byte[8]);
                namesBySlot?.Add(slotId, exercise.Name);

                slots.Add(new ExerciseSetSlot(
                    slotId,
                    SessionIdOf(dayIndex),
                    prescribed.Week.Sets,
                    exercise.Muscles
                        .Select(muscle => new MuscleLoad(MuscleId(muscle.Muscle), muscle.Contribution))
                        .ToList(),
                    // Isto kao WeeklySetPlanner: u bloku snage glavna dizanja se ne pomeraju.
                    IsMainLift: GoalPrescriptions.IsMainLift(goal, exercise.Type, prescribed.BaseRepRangeMax),
                    MaxSets: prescribed.MaxSets));
            }
        }

        return slots;
    }

    public static Guid SessionIdOf(int dayIndex)
    {
        return new Guid(dayIndex + 1, 0, 0, [0, 0, 0, 0, 0, 0, 0, 1]);
    }

    private static Dictionary<Guid, decimal> PrescribedVolume(IReadOnlyList<ExerciseSetSlot> slots)
    {
        return WeeklySetAllocation.Project(
            slots,
            slots.ToDictionary(slot => slot.Id, slot => slot.PrescribedSets),
            new Dictionary<Guid, decimal>());
    }

    private static bool IsDeload(PeriodizationModel model, int weekNumber)
    {
        return Periodization.ForWeek(model, weekNumber, 8, 12, 1, 3).IsDeload;
    }
}

/// <summary>Jedna izbalansirana nedelja ugrađenog šablona.</summary>
internal sealed record SimulatedWeek(
    string Name,
    WorkoutTemplate Template,
    ExperienceLevel Level,
    Goal Goal,
    IReadOnlyList<ExerciseSetSlot> Slots,
    IReadOnlyList<MuscleVolumeTarget> Targets,
    IReadOnlyDictionary<Guid, int> Allocated,
    IReadOnlyDictionary<Guid, string> ExerciseNames)
{
    /// <summary>Predložene serije vežbe, jedan broj po treningu u kome je ima.</summary>
    public IEnumerable<int> SetsOf(string exerciseName)
    {
        return Slots.Where(slot => ExerciseNames[slot.Id] == exerciseName).Select(slot => Allocated[slot.Id]);
    }

    public decimal Weekly(string muscle)
    {
        return WeeklySetAllocation
            .Project(Slots, Allocated, new Dictionary<Guid, decimal>())
            .GetValueOrDefault(TemplateWeekSimulation.MuscleId(muscle));
    }

    public decimal InSession(int dayIndex, string muscle)
    {
        return WeeklySetAllocation
            .ProjectPerSession(Slots, Allocated)
            .GetValueOrDefault((TemplateWeekSimulation.SessionIdOf(dayIndex), TemplateWeekSimulation.MuscleId(muscle)));
    }

    /// <summary>
    /// Isti propis i isti ciljevi, ali bez granice po treningu - tako je alokator radio pre
    /// nje, pa je ovo poređenje "pre" i "posle" na istom ulazu.
    /// </summary>
    public IReadOnlyDictionary<Guid, int> AllocatedWithoutSessionCeiling()
    {
        return WeeklySetAllocation.AllocateWithoutSessionCeiling(
            Slots,
            Targets,
            new Dictionary<Guid, decimal>(),
            new Dictionary<Guid, decimal>());
    }

    public MuscleVolumeTarget? TargetFor(string muscle)
    {
        var muscleGroupId = TemplateWeekSimulation.MuscleId(muscle);
        return Targets.FirstOrDefault(target => target.MuscleGroupId == muscleGroupId);
    }
}
