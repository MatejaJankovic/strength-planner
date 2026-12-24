using StrengthPlanner.Application.Templates;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;

namespace StrengthPlanner.Tests;

/// <summary>
/// Propis vežbe u jednoj nedelji. Generator ga je radio ugrađen u sebi, a dodavanje vežbe u blok koji teče
/// traži iste brojeve, pa su obe strane svedene na jednu funkciju (A3).
/// </summary>
public class ExercisePrescriptionsTests
{
    public static TheoryData<Goal, ExerciseType, bool, PeriodizationModel, ExperienceLevel> Grid()
    {
        var data = new TheoryData<Goal, ExerciseType, bool, PeriodizationModel, ExperienceLevel>();

        foreach (var goal in Enum.GetValues<Goal>())
        // Vežba na vreme nema opseg; njen propis drži TimedExerciseTests.
        foreach (var type in Enum.GetValues<ExerciseType>().Where(type => type != ExerciseType.Timed))
        foreach (var suitsLowReps in new[] { true, false })
        foreach (var model in Enum.GetValues<PeriodizationModel>())
        foreach (var level in Enum.GetValues<ExperienceLevel>())
        {
            data.Add(goal, type, suitsLowReps, model, level);
        }

        return data;
    }

    /// <summary>
    /// Stari račun generatora, prepisan ovde kao proveravač: opseg iz cilja i tipa vežbe, RIR iz cilja, serije
    /// iz nivoa, a pomeraj iz modela i nedelje. Od #200 serije staju na granici vežbe.
    /// </summary>
    [Theory]
    [MemberData(nameof(Grid))]
    public void ItReproducesWhatTheGeneratorUsedToDoInline(
        Goal goal,
        ExerciseType type,
        bool suitsLowReps,
        PeriodizationModel model,
        ExperienceLevel level)
    {
        var settings = GoalPrescriptions.ForExercise(goal, type, suitsLowReps);

        for (var week = 1; week <= Periodization.DurationWeeks(model); week++)
        {
            var expected = Periodization.ForWeek(
                model,
                level,
                week,
                settings.RepRangeMin,
                settings.RepRangeMax,
                GoalPrescriptions.ForGoal(goal).TargetRir,
                ExperienceProgramming.StartingSetsPerExercise(level));

            var actual = ExercisePrescriptions.For(goal, type, suitsLowReps, null, model, level, week);

            int? limit = type != ExerciseType.Isolation ? null : goal == Goal.Strength ? 4 : 5;

            Assert.Equal(expected with { Sets = Math.Min(expected.Sets, limit ?? int.MaxValue) }, actual.Week);
            Assert.Equal(limit, actual.MaxSets);
            Assert.Equal(settings.RepRangeMin, actual.BaseRepRangeMin);
            Assert.Equal(settings.RepRangeMax, actual.BaseRepRangeMax);
        }
    }

    /// <summary>
    /// Lični šablon kaže svoj opseg i svoje serije, i ostaju njegovi kroz ceo blok; pomeraj ide od njih.
    /// </summary>
    [Fact]
    public void ATemplateRangeAndSets_ReplaceTheDerivedOnes_AndStayTheBase()
    {
        var model = PeriodizationModel.LinearRising;
        var level = ExperienceLevel.Intermediate;

        for (var week = 1; week <= Periodization.DurationWeeks(model); week++)
        {
            var actual = ExercisePrescriptions.For(
                Goal.Hypertrophy,
                ExerciseType.Compound,
                true,
                null,
                model,
                level,
                week,
                templateRepRangeMin: 5,
                templateRepRangeMax: 5,
                templateSets: 5);

            Assert.Equal(5, actual.BaseRepRangeMin);
            Assert.Equal(5, actual.BaseRepRangeMax);
            Assert.Equal(
                Periodization.ForWeek(model, level, week, 5, 5, GoalPrescriptions.ForGoal(Goal.Hypertrophy).TargetRir, 5),
                actual.Week);
        }
    }

    /// <summary>
    /// Vlasnikov izbor (docs/features/sets-and-reps-analysis.md): izolacija ne ide preko 4 serije u bloku snage ni preko 5
    /// u bloku hipertrofije, a talas kroz blok i dalje diže glavna dizanja.
    /// </summary>
    [Theory]
    [InlineData(Goal.Strength, ExerciseType.Compound, "3 4 4 5 5")]
    [InlineData(Goal.Strength, ExerciseType.Isolation, "3 4 4 4 4")]
    [InlineData(Goal.Hypertrophy, ExerciseType.Isolation, "3 4 4 5 5")]
    public void TheWaveOfALinearBlock_StopsAtTheLimitOfTheExercise(Goal goal, ExerciseType type, string expected)
    {
        var sets = Enumerable.Range(1, 5).Select(week =>
            ExercisePrescriptions.For(goal, type, true, null, PeriodizationModel.LinearRising, ExperienceLevel.Advanced, week).Week.Sets);

        Assert.Equal(expected, string.Join(' ', sets));
    }

    /// <summary>Broj koji je vežbač sam upisao u šablon stoji; granica samo ne da talasu da ga digne.</summary>
    [Fact]
    public void TheLiftersOwnNumberOfSets_StandsAboveTheLimit()
    {
        var sets = Enumerable.Range(1, 5).Select(week => ExercisePrescriptions.For(
            Goal.Strength, ExerciseType.Isolation, true, null, PeriodizationModel.LinearRising, ExperienceLevel.Advanced, week, 10, 15, 6)).ToList();

        Assert.Equal([5, 6, 6, 6, 6], sets.Select(item => item.Week.Sets));
        Assert.All(sets, item => Assert.Equal(6, item.MaxSets));
    }

    /// <summary>
    /// Mrtvo dizanje nosi svoju granicu od 4 serije. Kao glavno dizanje bloka snage je nema i ide sa talasom, a na 8-12 iz
    /// ličnog šablona je i tamo ima. Broj koji je vežbač sam upisao u šablon stoji.
    /// </summary>
    [Theory]
    [InlineData(Goal.Hypertrophy, null, null, "3 4 4 4 4", 4)]
    [InlineData(Goal.Strength, null, null, "3 4 4 5 5", null)]
    [InlineData(Goal.Strength, 12, 4, "3 4 4 4 4", 4)]
    [InlineData(Goal.Hypertrophy, null, 6, "5 6 6 6 6", 6)]
    public void TheDeadlift_BringsItsOwnLimit_WhereItIsNotAMainLift(
        Goal goal, int? ownRepRangeMax, int? ownSets, string expected, int? expectedLimit)
    {
        var deadlift = ExerciseCatalog.Find("Deadlift")!;
        var weeks = Enumerable.Range(1, 5).Select(week => ExercisePrescriptions.For(
            goal, deadlift.Type, deadlift.SuitsLowReps, deadlift.MaxSets, PeriodizationModel.LinearRising,
            ExperienceLevel.Advanced, week, ownRepRangeMax - 4, ownRepRangeMax, ownSets)).ToList();

        Assert.Equal(expected, string.Join(' ', weeks.Select(item => item.Week.Sets)));
        Assert.All(weeks, item => Assert.Equal(expectedLimit, item.MaxSets));
    }

    /// <summary>
    /// Granicu poštuje i balansiranje: u nedeljama hipertrofije ugrađenih šablona mrtvo dizanje nikad nema više od 4, a bez
    /// nje je stizalo do 6.
    /// </summary>
    [Fact]
    public void BalancingNeverRaisesTheDeadliftPastItsLimit()
    {
        var sets = TemplateWeekSimulation.EveryTrainingWeek()
            .Where(week => week.Goal != Goal.Strength)
            .SelectMany(week => week.SetsOf("Deadlift"))
            .ToList();

        Assert.NotEmpty(sets);
        Assert.Equal(4, sets.Max());
    }

    /// <summary>
    /// Granica je samo za izolaciju: složena vežba i vežba na vreme iz ličnog šablona zadržavaju ceo talas. Prva verzija
    /// je i njih sekla na 6, protiv primera iz uputstva (6 serija → 7 u petoj nedelji).
    /// </summary>
    [Theory]
    [InlineData(ExerciseType.Compound, 6, "5 6 6 7 7")]
    [InlineData(ExerciseType.Compound, 8, "7 8 8 9 9")]
    [InlineData(ExerciseType.Timed, 8, "7 8 8 9 9")]
    public void OtherExercises_KeepTheirWholeWave(ExerciseType type, int ownSets, string expected)
    {
        var weeks = Enumerable.Range(1, 5).Select(week => ExercisePrescriptions.For(
            Goal.Hypertrophy, type, true, null, PeriodizationModel.LinearRising, ExperienceLevel.Advanced, week, templateSets: ownSets)).ToList();

        Assert.Equal(expected, string.Join(' ', weeks.Select(item => item.Week.Sets)));
        Assert.All(weeks, item => Assert.Null(item.MaxSets));
    }

    /// <summary>
    /// Deload polovi polazni broj serija, a za vežbu koja u osnovnoj nedelji nema red taj broj se izvodi iz
    /// propisa nedelje (<see cref="Periodization.BaseSetsFrom"/>). To važi samo ako se propis te funkcije može
    /// obrnuti: dodata vežba se izvodi nazad na broj serija koji nivo propisuje iz svake nedelje koju granica nije
    /// možda skratila, a takva u svakom bloku sa talasom postoji.
    /// </summary>
    [Theory]
    [MemberData(nameof(Grid))]
    public void TheBaseSetsOfAnAddedExercise_CanBeRecoveredFromAWeekThatShowsThem(
        Goal goal,
        ExerciseType type,
        bool suitsLowReps,
        PeriodizationModel model,
        ExperienceLevel level)
    {
        var startingSets = ExperienceProgramming.StartingSetsPerExercise(level);
        var readable = 0;

        for (var week = 1; week <= Periodization.DurationWeeks(model); week++)
        {
            // Nedelja koja je deload po obliku modela nema šta da se izvodi: tu se serije prepolove.
            if (Periodization.ForWeek(model, week, 8, 12, 2, startingSets).IsDeload)
            {
                continue;
            }

            var prescribed = ExercisePrescriptions.For(goal, type, suitsLowReps, null, model, level, week);
            if (prescribed.Week.Sets >= prescribed.MaxSets)
            {
                continue;
            }

            readable++;
            Assert.Equal(startingSets, Periodization.BaseSetsFrom(model, week, prescribed.Week.Sets, prescribed.BaseRepRangeMax));
        }

        // Ravan blok nema talas, pa mu svaka nedelja nosi polazni broj i kad stoji tačno na granici.
        Assert.True(readable > 0 || model == PeriodizationModel.Flat);
    }
}
