using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;

namespace StrengthPlanner.Tests;

/// <summary>
/// Popust za broj serija ide u oba smera: težina za više serija iz maksimuma, i maksimum iz serija odrađenih na toj težini.
/// </summary>
public class SetFatigueTests
{
    private static readonly E1RmCalculator Calculator = new();

    /// <summary>
    /// 72,5 kg x 8 uz RIR 1 je maksimum od 94,25. Kad je težina računata za četiri serije, poslednja odrađena traži 97,16, bilo da
    /// ih je bilo četiri, dve (balansiranje ume da skine) ili šest (ume i da doda). Zagrevanje pre njih ne menja ništa.
    /// </summary>
    [Theory]
    [InlineData(1, 1, 0, 94.25)]
    [InlineData(4, 1, 0, 94.25)]
    [InlineData(1, 4, 0, 97.16)]
    [InlineData(2, 4, 0, 97.16)]
    [InlineData(4, 4, 0, 97.16)]
    [InlineData(6, 4, 0, 97.16)]
    [InlineData(4, 4, 2, 97.16)]
    public void TheLastSet_IsReadAsTheLastOneTheLoadWasWorkedOutFor(
        int sets, int setsBehindTheLoad, int warmUps, decimal expectedKg)
    {
        var logged = Enumerable.Repeat(new LoggedSet(40m, 8, 3), warmUps)
            .Concat(Enumerable.Repeat(new LoggedSet(72.5m, 8, 1), sets))
            .ToList();

        Assert.Equal(expectedKg, Math.Round(Calculator.BestPlanningEstimate(logged, setsBehindTheLoad)!.Value, 2));
        // Prikazana procena ne zna za broj serija.
        Assert.Equal(94.25m, Calculator.BestEstimate(logged));
    }

    /// <summary>Ko se stvarno umara čita se iz prve serije: 8 uz RIR 2, 1, 0, pa 7 do otkaza.</summary>
    [Fact]
    public void WhenTheLaterSetsAreHarder_TheFirstOneDecides()
    {
        LoggedSet[] logged = [new(75m, 8, 2), new(75m, 8, 1), new(75m, 8, 0), new(75m, 7, 0)];

        Assert.Equal(Calculator.BestEstimate(logged), Calculator.BestPlanningEstimate(logged, 4));
    }

    /// <summary>Serija koja nije poslednja broji se po svom rednom broju, bez zagrevanja: druga od četiri nosi 1%, ne 3%.</summary>
    [Fact]
    public void ASetInBetween_CountsByItsOwnNumber()
    {
        LoggedSet[] logged =
            [new(40m, 8, 3), new(50m, 8, 3), new(75m, 8, 1), new(75m, 8, 1), new(75m, 7, 0), new(75m, 6, 0)];

        Assert.Equal(97.5m / 0.99m, Calculator.BestPlanningEstimate(logged, 4));
    }

    [Fact]
    public void ASetTooFarFromFailure_IsNoEvidenceHereEither()
    {
        Assert.Null(Calculator.BestPlanningEstimate([new LoggedSet(60m, 8, 5), new LoggedSet(60m, 15, 1)], 2));
    }

    /// <summary>Težina preuzeta iz ranije nedelje računata je za njene serije, dokle god je propis isti.</summary>
    [Fact]
    public void ALoadTakenOver_WasWorkedOutForTheSetsOfTheFirstWeekOfTheRun()
    {
        var current = new LoadPrescription(8, 12, 1, 6);
        LoadPrescription[] earlier = [new(8, 12, 1, 5), new(8, 12, 1, 4), new(6, 10, 1, 3), new(8, 12, 1, 2)];

        Assert.Equal(4, SetFatigue.SetsBehindTheLoad(current, earlier));
        Assert.Equal(6, SetFatigue.SetsBehindTheLoad(current, earlier.Skip(2)));
        Assert.Equal(6, SetFatigue.SetsBehindTheLoad(current, []));
    }

    /// <summary>Kako vežbač radi ono što mu je nuđeno; brojevi u serijama su uvek oni iz forme.</summary>
    public enum Habit
    {
        AsAsked,
        OneSetLess,
        TwoSetsLess,
        TwoSetsMore,
        LighterSetsBefore,
        LighterSetsAfter
    }

    /// <summary>
    /// Vežbač dve godine upisuje tačno ono što forma nudi: dno opsega uz ciljni RIR, u svakoj seriji. Snaga mu se po tim serijama
    /// ne menja, pa ni početna težina bloka ne sme. Dok se maksimum čitao kao da je svaka serija prva, ravan blok je sa 95 kg
    /// za godinu dana pao na 72,5 (prvi pregled #205). Dok se čitao po rednom broju serije, padao je svako ko uradi seriju
    /// manje, a rastao je obrnut blok koji istoj težini doda seriju (drugi pregled).
    ///
    /// Više maksimuma i koraka je namerno: jedan broj (130 kg na 2,5) je drugi od ta dva kvara sakrio u zaokruživanju.
    /// Drugi blok sme da se razlikuje od prvog za korak, jer prvi polazi od unetog maksimuma; od njega je isto.
    /// </summary>
    [Theory]
    [MemberData(nameof(Blocks))]
    public void ConfirmingTheForm_KeepsTheStartOfEveryBlock(Goal goal, PeriodizationModel model, Habit habit)
    {
        var moved = new List<string>();

        foreach (var (stepKg, bodyweightKg) in new[] { (2.5m, 0m), (5m, 0m), (2m, 0m), (1m, 51.2m), (1m, 80m) })
        foreach (var baseSetsByDay in new[] { new[] { 1 }, new[] { 3 }, new[] { 4 }, new[] { 6 }, new[] { 3, 4 } })
        for (var maximumKg = 130m; maximumKg <= 300m; maximumKg += 32.5m)
        {
            var starts = BlockStarts(goal, model, habit, baseSetsByDay, stepKg, bodyweightKg, maximumKg);

            if (starts.Skip(1).Any(startKg => startKg != starts[1]) || Math.Abs(starts[1] - starts[0]) > stepKg)
            {
                moved.Add($"{maximumKg} kg, korak {stepKg}, telo {bodyweightKg}, serija {string.Join("+", baseSetsByDay)}: "
                          + string.Join(" ", starts));
            }
        }

        Assert.True(moved.Count == 0, string.Join(Environment.NewLine, moved.Take(10)));
    }

    public static TheoryData<Goal, PeriodizationModel, Habit> Blocks()
    {
        var data = new TheoryData<Goal, PeriodizationModel, Habit>();
        foreach (var goal in Enum.GetValues<Goal>())
        foreach (var model in Enum.GetValues<PeriodizationModel>())
        foreach (var habit in Enum.GetValues<Habit>())
        {
            // Blok održavanja je uvek ravan.
            if (goal == Goal.Maintenance && model != PeriodizationModel.Flat)
            {
                continue;
            }

            data.Add(goal, model, habit);
        }

        return data;
    }

    /// <summary>Težina prve nedelje svakog bloka kroz dve godine; vežba može da bude na dva dana sa različitim brojem serija.</summary>
    private static List<decimal> BlockStarts(
        Goal goal,
        PeriodizationModel model,
        Habit habit,
        IReadOnlyList<int> baseSetsByDay,
        decimal stepKg,
        decimal bodyweightKg,
        decimal maximumKg)
    {
        var goalPrescription = GoalPrescriptions.ForGoal(goal);
        var records = new List<OneRepMaxSample> { new(maximumKg, OneRepMaxSource.Manual, DateTime.UnixEpoch) };
        var starts = new List<decimal>();

        for (var week = 0; week < 104;)
        {
            var last = new (decimal LiftedKg, decimal ProgressionKg)?[baseSetsByDay.Count];
            var trained = baseSetsByDay.Select(_ => new Stack<LoadPrescription>()).ToList();

            for (var weekOfBlock = 1; weekOfBlock <= Periodization.DurationWeeks(model); weekOfBlock++, week++)
            for (var day = 0; day < baseSetsByDay.Count; day++)
            {
                var asked = Periodization.ForWeek(
                    model,
                    weekOfBlock,
                    goalPrescription.RepRangeMin,
                    goalPrescription.RepRangeMax,
                    goalPrescription.TargetRir,
                    baseSetsByDay[day]);
                if (asked.IsDeload)
                {
                    continue;
                }

                var now = DateTime.UnixEpoch.AddDays(7 * week + 1 + 3 * day);
                var prescription = new LoadPrescription(asked.RepRangeMin, asked.RepRangeMax, asked.TargetRir, asked.Sets);
                var baselineKg = OneRepMaxBaseline.Select(
                    records, now, TrainingConstants.OneRepMaxLookbackDays, allowStaleFallback: true)!.Value;
                var loadKg = last[day] is { } done
                    ? NextWeekLoad.For(
                        done.LiftedKg, done.ProgressionKg, trained[day].Peek(), prescription, false, baselineKg, stepKg, bodyweightKg)!.Value
                    : StartingLoad.FromOneRepMax(Calculator, baselineKg, prescription, bodyweightKg, stepKg)!.Value;

                if (weekOfBlock == 1 && day == 0)
                {
                    starts.Add(loadKg);
                }

                var sets = Logged(habit, loadKg, prescription, stepKg, bodyweightKg);
                records.Add(new OneRepMaxSample(
                    Math.Round(
                        Calculator.BestPlanningEstimate(sets, SetFatigue.SetsBehindTheLoad(prescription, trained[day]))!.Value, 2),
                    OneRepMaxSource.Estimated,
                    now));

                var working = WorkingLoad.Select(sets)!;
                last[day] = (
                    working.ReferenceWeightKg,
                    new ProgressionEngine().ComputeNext(
                        working.ReferenceWeightKg, working.WorkingSets, asked.TargetRir, asked.RepRangeMin, asked.RepRangeMax,
                        stepKg, bodyweightKg, GoalPrescriptions.StepsLoadAtTopOfRange(goal)).NextWeightKg);
                trained[day].Push(prescription);
            }
        }

        return starts;
    }

    private static List<LoggedSet> Logged(
        Habit habit, decimal loadKg, LoadPrescription asked, decimal stepKg, decimal bodyweightKg)
    {
        var heavy = habit switch
        {
            Habit.OneSetLess => asked.Sets - 1,
            Habit.TwoSetsLess => asked.Sets - 2,
            Habit.TwoSetsMore => asked.Sets + 2,
            Habit.LighterSetsBefore or Habit.LighterSetsAfter => 1,
            _ => asked.Sets
        };
        var lighterKg = Math.Max(0m, WeightMath.FloorToStep(loadKg * 0.8m, stepKg));
        var lighter = habit is Habit.LighterSetsBefore or Habit.LighterSetsAfter ? asked.Sets - 1 : 0;

        var heavySets = Enumerable.Repeat(Set(loadKg), Math.Max(1, heavy));
        var lighterSets = Enumerable.Repeat(Set(lighterKg), lighter);

        return (habit == Habit.LighterSetsBefore ? lighterSets.Concat(heavySets) : heavySets.Concat(lighterSets)).ToList();

        LoggedSet Set(decimal weightKg) => new(weightKg, asked.RepRangeMin, asked.TargetRir, false, bodyweightKg);
    }
}
