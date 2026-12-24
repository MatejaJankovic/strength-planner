using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;

namespace StrengthPlanner.Tests;

/// <summary>
/// Popust za broj serija ide u oba smera: težina za više serija iz maksimuma, i maksimum iz serije koja nije bila prva.
/// </summary>
public class SetFatigueTests
{
    private static readonly E1RmCalculator Calculator = new();

    /// <summary>
    /// 72,5 kg x 8 uz RIR 1 je maksimum od 94,25; ista serija kao četvrta po redu traži 97,16. Lakša serija pre nje (zagrevanje) se
    /// ne broji, a ni serija preko propisanih: balansiranje ume da doda dve.
    /// </summary>
    [Theory]
    [InlineData(1, 4, 0, 94.25)]
    [InlineData(4, 4, 0, 97.16)]
    [InlineData(6, 4, 0, 97.16)]
    [InlineData(4, 4, 2, 97.16)]
    [InlineData(1, 4, 2, 94.25)]
    public void ALaterSet_SaysMoreThanTheFirst(int sets, int prescribedSets, int warmUps, decimal expectedKg)
    {
        var logged = Enumerable.Repeat(new LoggedSet(40m, 8, 3), warmUps)
            .Concat(Enumerable.Repeat(new LoggedSet(72.5m, 8, 1), sets))
            .ToList();

        Assert.Equal(expectedKg, Math.Round(Calculator.BestPlanningEstimate(logged, prescribedSets)!.Value, 2));
        // Prikazana procena ne zna za redosled, pa je ista za jednu i za šest serija.
        Assert.Equal(94.25m, Calculator.BestEstimate(logged));
    }

    /// <summary>Ko se stvarno umara čita se iz prve serije: 8 uz RIR 2, 1, 0, 0.</summary>
    [Fact]
    public void WhenTheLaterSetsAreHarder_TheFirstOneDecides()
    {
        LoggedSet[] logged = [new(75m, 8, 2), new(75m, 8, 1), new(75m, 8, 0), new(75m, 7, 0)];

        Assert.Equal(Calculator.BestEstimate(logged), Calculator.BestPlanningEstimate(logged, 4));
    }

    [Fact]
    public void ASetTooFarFromFailure_IsNoEvidenceHereEither()
    {
        Assert.Null(Calculator.BestPlanningEstimate([new LoggedSet(60m, 8, 5), new LoggedSet(60m, 15, 1)], 2));
    }

    /// <summary>
    /// Vežbač godinu dana upisuje tačno ono što forma nudi: dno opsega uz ciljni RIR, u svakoj seriji. Snaga mu se po tim serijama
    /// ne menja, pa ni početna težina bloka ne sme. Dok se maksimum čitao kao da je svaka serija prva, ravan blok je sa 95 kg
    /// za godinu dana pao na 72,5 (pregled #205). Balansiranje dodaje dve serije preko propisa, i ni to ne sme da gura naviše.
    ///
    /// Obrnut blok na kraju nosi istu težinu sa više serija, pa drugi blok ume da krene jedan korak više. Od njega je isto.
    /// </summary>
    [Theory]
    [MemberData(nameof(Blocks))]
    public void LoggingExactlyWhatIsAsked_KeepsTheStartOfEveryBlock(
        Goal goal, PeriodizationModel model, int baseSets, int setsAddedByBalancing, decimal bodyweightKg)
    {
        const decimal StepKg = 2.5m;
        var (repsMin, repsMax) = goal == Goal.Strength ? (3, 6) : (8, 12);
        var records = new List<OneRepMaxSample> { new(130m, OneRepMaxSource.Manual, DateTime.UnixEpoch) };
        var starts = new List<decimal>();

        for (var week = 0; week < 48;)
        {
            (decimal LiftedKg, decimal ProgressionKg, LoadPrescription Prescription)? last = null;

            for (var weekOfBlock = 1; weekOfBlock <= Periodization.DurationWeeks(model); weekOfBlock++, week++)
            {
                var asked = Periodization.ForWeek(
                    model, weekOfBlock, repsMin, repsMax, GoalPrescriptions.ForGoal(goal).TargetRir, baseSets);
                if (asked.IsDeload)
                {
                    continue;
                }

                var now = DateTime.UnixEpoch.AddDays(7 * week + 1);
                var prescription = new LoadPrescription(asked.RepRangeMin, asked.RepRangeMax, asked.TargetRir, asked.Sets);
                var maximumKg = OneRepMaxBaseline.Select(
                    records, now, TrainingConstants.OneRepMaxLookbackDays, allowStaleFallback: true)!.Value;
                var loadKg = last is { } done
                    ? NextWeekLoad.For(
                        done.LiftedKg, done.ProgressionKg, done.Prescription, prescription, false, maximumKg, StepKg, bodyweightKg)!.Value
                    : StartingLoad.FromOneRepMax(Calculator, maximumKg, prescription, bodyweightKg, StepKg)!.Value;

                if (last is null)
                {
                    starts.Add(loadKg);
                }

                var sets = Enumerable
                    .Repeat(new LoggedSet(loadKg, asked.RepRangeMin, asked.TargetRir, false, bodyweightKg), asked.Sets + setsAddedByBalancing)
                    .ToList();
                records.Add(new OneRepMaxSample(
                    Math.Round(Calculator.BestPlanningEstimate(sets, asked.Sets)!.Value, 2), OneRepMaxSource.Estimated, now));
                last = (
                    loadKg,
                    new ProgressionEngine().ComputeNext(
                        loadKg, sets.Select(set => set.ToWorkingSet()).ToList(), asked.TargetRir, asked.RepRangeMin,
                        asked.RepRangeMax, StepKg, bodyweightKg).NextWeightKg,
                    prescription);
            }
        }

        var settledKg = starts[1];
        Assert.All(starts.Skip(1), startKg => Assert.Equal(settledKg, startKg));
        Assert.InRange(settledKg - starts[0], 0m, model == PeriodizationModel.Inverse ? StepKg : 0m);
    }

    public static TheoryData<Goal, PeriodizationModel, int, int, decimal> Blocks()
    {
        var data = new TheoryData<Goal, PeriodizationModel, int, int, decimal>();
        foreach (var goal in new[] { Goal.Hypertrophy, Goal.Strength })
        foreach (var model in new[] { PeriodizationModel.Flat, PeriodizationModel.LinearRising, PeriodizationModel.Inverse })
        foreach (var baseSets in new[] { 1, 3, 4, 6 })
        foreach (var added in new[] { 0, 2 })
        foreach (var bodyweightKg in new[] { 0m, 51.2m })
        {
            data.Add(goal, model, baseSets, added, bodyweightKg);
        }

        return data;
    }
}
