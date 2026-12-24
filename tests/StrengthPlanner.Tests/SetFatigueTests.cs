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

    /// <summary>
    /// Posle nedelje sa više od 12 ponavljanja težina se ne računa iz maksimuma nego iz same težine, pa niz ide i preko
    /// drugog propisa. Uz lični šablon 12-15 u linearnom bloku početna težina je inače za dve godine išla sa 67,5 na 95 kg.
    /// </summary>
    [Fact]
    public void AfterARangeTheEstimateCannotRead_TheRunGoesOnAcrossPrescriptions()
    {
        LoadPrescription[] earlier = [new(11, 14, 1, 4), new(12, 15, 2, 3), new(6, 10, 2, 2)];

        Assert.Equal(3, SetFatigue.SetsBehindTheLoad(new LoadPrescription(8, 12, 1, 5), earlier));
        Assert.Equal(2, SetFatigue.SetsBehindTheLoad(new LoadPrescription(6, 10, 2, 5), earlier.Skip(2)));
    }

    /// <summary>
    /// Iz 100 kg za 4 serije od 8 uz RIR 1 dobija se 72,5 (74,6 pre zaokruživanja). Odrađeno po planu to je 97,16, ali razlika je
    /// zaokruživanje, pa maksimum ostaje 100. Lakša težina, ponavljanje manje ili manja rezerva su podatak i važi procena.
    /// </summary>
    [Theory]
    [InlineData(72.5, 8, 1, 100)]
    [InlineData(72.5, 9, 2, 102.15)]
    [InlineData(70, 8, 1, 93.81)]
    [InlineData(72.5, 7, 1, 94.67)]
    [InlineData(72.5, 8, 0, 94.67)]
    public void ASessionDoneAsAsked_KeepsTheMaximumItsLoadCameFrom(decimal weightKg, int reps, int rir, decimal expectedKg)
    {
        var logged = Enumerable.Repeat(new LoggedSet(weightKg, reps, rir), 4).ToList();

        var maximumKg = PlanningMaximum.From(Calculator, logged, new LoadPrescription(8, 12, 1, 4), 100m, 2.5m);

        Assert.Equal(expectedKg, Math.Round(maximumKg!.Value, 2));
    }

    [Fact]
    public void OneSetShortOfThePlan_IsEnoughForTheEstimateToStand()
    {
        LoggedSet[] logged = [new(72.5m, 8, 1), new(72.5m, 8, 1), new(72.5m, 8, 0), new(72.5m, 8, 1)];
        var asked = new LoadPrescription(8, 12, 1, 4);

        Assert.Equal(97.16m, Math.Round(PlanningMaximum.From(Calculator, logged, asked, 100m, 2.5m)!.Value, 2));
        Assert.Equal(97.16m, Math.Round(PlanningMaximum.From(Calculator, logged, asked, null, 2.5m)!.Value, 2));
        // Serija od koje se ne čita procena ne potvrđuje ni raniji maksimum.
        Assert.Null(PlanningMaximum.From(Calculator, [new LoggedSet(72.5m, 15, 1)], asked, 100m, 2.5m));
    }

    /// <summary>Maksimum je osporen samo zapisom posle njega koji kaže manje; raniji slabiji zapisi su napredak.</summary>
    [Theory]
    [InlineData(new[] { 94.0, 96, 100 }, 100.0)]
    [InlineData(new[] { 94.0, 100, 100 }, 100.0)]
    [InlineData(new[] { 100.0, 97 }, null)]
    [InlineData(new[] { 100.0, 97, 100 }, null)]
    [InlineData(new double[0], null)]
    public void AMaximumIsDisputed_ByALaterRecordThatSaysLess(double[] recordsKg, double? expectedKg)
    {
        var samples = recordsKg
            .Select((valueKg, day) => new OneRepMaxSample((decimal)valueKg, OneRepMaxSource.Estimated, DateTime.UnixEpoch.AddDays(day)))
            .ToList();

        Assert.Equal((decimal?)expectedKg, OneRepMaxBaseline.SelectUndisputed(samples, DateTime.UnixEpoch.AddDays(10), 56, true));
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

    /// <summary>Blok u planu; opseg je onaj koji cilj propisuje, osim kad lični šablon traži svoj.</summary>
    public sealed record PlannedBlock(Goal Goal, PeriodizationModel Model, int? RepsMin = null, int? RepsMax = null);

    /// <summary>
    /// Vežbač godinama upisuje tačno ono što forma nudi: dno opsega uz ciljni RIR, u svakoj seriji. Snaga mu se po tim serijama
    /// ne menja, pa ni početna težina bloka ne sme. Svaki pregled #205 je ovde našao po jedan kvar:
    ///
    /// - dok se maksimum čitao kao da je svaka serija prva, ravan blok je sa 95 kg za godinu dana pao na 72,5;
    /// - dok se čitao po rednom broju serije, padao je svako ko uradi seriju manje, a rastao je obrnut blok koji istoj
    ///   težini doda seriju;
    /// - dok se u maksimum upisivao i gubitak od zaokruživanja, padao je plan koji smenjuje hipertrofiju i snagu.
    ///
    /// Više maksimuma i koraka je namerno: jedan broj (130 kg na 2,5) je drugi kvar sakrio u zaokruživanju.
    /// </summary>
    [Theory]
    [MemberData(nameof(Plans))]
    public void ConfirmingTheForm_KeepsTheStartOfEveryBlock(string plan, Habit habit)
    {
        var moved = new List<string>();

        foreach (var (stepKg, bodyweightKg) in new[] { (2.5m, 0m), (5m, 0m), (2m, 0m), (1m, 51.2m), (1m, 80m) })
        foreach (var baseSetsByDay in new[] { new[] { 1 }, new[] { 4 }, new[] { 6 }, new[] { 3, 4 } })
        for (var maximumKg = 130m; maximumKg <= 300m; maximumKg += 32.5m)
        {
            var starts = BlockStarts(BlocksOf[plan], habit, baseSetsByDay, stepKg, bodyweightKg, maximumKg);

            if (starts.Any(startKg => startKg != starts[0]))
            {
                moved.Add($"{maximumKg} kg, korak {stepKg}, telo {bodyweightKg}, serija {string.Join("+", baseSetsByDay)}: "
                          + string.Join(" ", starts));
            }
        }

        Assert.True(moved.Count == 0, string.Join(Environment.NewLine, moved.Take(10)));
    }

    private static readonly Dictionary<string, PlannedBlock[]> BlocksOf = new()
    {
        ["hipertrofija, ravan"] = [new(Goal.Hypertrophy, PeriodizationModel.Flat)],
        ["hipertrofija, linearan"] = [new(Goal.Hypertrophy, PeriodizationModel.LinearRising)],
        ["hipertrofija, obrnut"] = [new(Goal.Hypertrophy, PeriodizationModel.Inverse)],
        ["hipertrofija, stari linearan"] = [new(Goal.Hypertrophy, PeriodizationModel.Linear)],
        ["snaga, ravan"] = [new(Goal.Strength, PeriodizationModel.Flat)],
        ["snaga, linearan"] = [new(Goal.Strength, PeriodizationModel.LinearRising)],
        ["snaga, obrnut"] = [new(Goal.Strength, PeriodizationModel.Inverse)],
        ["održavanje"] = [new(Goal.Maintenance, PeriodizationModel.Flat)],
        ["hipertrofija pa snaga, linearan"] =
            [new(Goal.Hypertrophy, PeriodizationModel.LinearRising), new(Goal.Strength, PeriodizationModel.LinearRising)],
        ["hipertrofija pa snaga, obrnut"] =
            [new(Goal.Hypertrophy, PeriodizationModel.Inverse), new(Goal.Strength, PeriodizationModel.Inverse)],
        ["hipertrofija, snaga, održavanje"] =
        [
            new(Goal.Hypertrophy, PeriodizationModel.LinearRising),
            new(Goal.Strength, PeriodizationModel.LinearRising),
            new(Goal.Maintenance, PeriodizationModel.Flat)
        ]
    };

    public static TheoryData<string, Habit> Plans()
    {
        var data = new TheoryData<string, Habit>();
        foreach (var plan in BlocksOf.Keys)
        foreach (var habit in Enum.GetValues<Habit>())
        {
            data.Add(plan, habit);
        }

        return data;
    }

    /// <summary>
    /// Izolacija ličnog šablona preko 12 ponavljanja nosi težinu bez maksimuma i zaokružuje je na najbliži korak, pa ume da ode
    /// korak-dva naviše i bez popusta. Popust tu ne sme ništa da doda.
    /// </summary>
    [Theory]
    [InlineData(12, 15)]
    [InlineData(10, 15)]
    [InlineData(10, 20)]
    [InlineData(8, 15)]
    public void AboveTwelveReps_TheAllowanceAddsNoDriftOfItsOwn(int repsMin, int repsMax)
    {
        PlannedBlock[] blocks = [new(Goal.Hypertrophy, PeriodizationModel.LinearRising, repsMin, repsMax)];
        var changes = new[] { 2.5m, 2m, 1m }
            .SelectMany(stepKg => Enumerable.Range(0, 24).Select(index => (StepKg: stepKg, MaximumKg: 30m + 5.5m * index)))
            .Select(lifter => (
                With: Change(lifter.StepKg, lifter.MaximumKg, allowance: true),
                Without: Change(lifter.StepKg, lifter.MaximumKg, allowance: false)))
            .ToList();

        Assert.InRange(changes.Average(change => change.With) - changes.Average(change => change.Without), -0.01m, 0.01m);

        decimal Change(decimal stepKg, decimal maximumKg, bool allowance)
        {
            var starts = BlockStarts(blocks, Habit.AsAsked, [4], stepKg, 0m, maximumKg, allowance);
            return starts[^1] / starts[0] - 1;
        }
    }

    /// <summary>
    /// Maksimum koji je previsok, unet ili zato što snaga pada, ne sme da se održi: lake nedelje svakog bloka ga odrade po planu,
    /// a teške ne mogu. Dok se zadržavao bez obzira na njih, na mašini od 5 kg je i u trećoj godini skoro svaka druga
    /// serija bila ispod dna opsega (četvrti pregled #205). Vežbač upisuje stvarnu rezervu, a svaka serija ga košta 2%.
    /// </summary>
    [Theory]
    [InlineData(1.10, 0)]
    [InlineData(1.25, 0)]
    [InlineData(1.00, 0.01)]
    public void AMaximumThatIsTooHigh_DoesNotLast(double typed, double weeklyLoss)
    {
        var stuck = new List<string>();

        foreach (var stepKg in new[] { 2m, 2.5m, 5m })
        for (var strengthKg = 30m; strengthKg <= 150m; strengthKg += 7.5m)
        {
            var (missed, all) = (0, 0);
            BlockStarts(
                BlocksOf["hipertrofija, linearan"], Habit.AsAsked, [4], stepKg, 0m, Math.Round(strengthKg * (decimal)typed, 2),
                lifter: (week, loadKg, asked) =>
                {
                    var today = (double)strengthKg * Math.Pow(1 - weeklyLoss, Math.Min(week, 30));
                    var sets = Enumerable.Range(0, asked.Sets).Select(set =>
                    {
                        var capacity = Math.Max(1, (int)Math.Floor(30 * (today * Math.Pow(0.98, set) / (double)loadKg - 1) + 1e-9));
                        var reps = Math.Min(
                            asked.RepRangeMax, Math.Max(capacity - asked.TargetRir, Math.Min(asked.RepRangeMin, capacity)));
                        return new LoggedSet(loadKg, reps, Math.Min(5, capacity - reps));
                    }).ToList();

                    if (week >= 104)
                    {
                        missed += sets.Count(set => set.Reps < asked.RepRangeMin);
                        all += sets.Count;
                    }

                    return sets;
                });

            if (missed > 0.35 * all)
            {
                stuck.Add($"{strengthKg} kg, korak {stepKg}: {missed} od {all} ispod dna");
            }
        }

        Assert.True(stuck.Count == 0, string.Join(Environment.NewLine, stuck));
    }

    /// <summary>
    /// Težina prve nedelje svakog bloka iste vrste kao prvi, kroz oko tri godine; vežba može da bude na dva dana sa različitim
    /// brojem serija.
    /// </summary>
    private static List<decimal> BlockStarts(
        IReadOnlyList<PlannedBlock> plan,
        Habit habit,
        IReadOnlyList<int> baseSetsByDay,
        decimal stepKg,
        decimal bodyweightKg,
        decimal maximumKg,
        bool allowance = true,
        Func<int, decimal, LoadPrescription, List<LoggedSet>>? lifter = null)
    {
        var records = new List<OneRepMaxSample> { new(maximumKg, OneRepMaxSource.Manual, DateTime.UnixEpoch) };
        var starts = new List<decimal>();

        for (int week = 0, index = 0; week < 156; index++)
        {
            var block = plan[index % plan.Count];
            var goalPrescription = GoalPrescriptions.ForGoal(block.Goal);
            var last = new (decimal LiftedKg, decimal ProgressionKg)?[baseSetsByDay.Count];
            var trained = baseSetsByDay.Select(_ => new Stack<LoadPrescription>()).ToList();

            for (var weekOfBlock = 1; weekOfBlock <= Periodization.DurationWeeks(block.Model); weekOfBlock++, week++)
            for (var day = 0; day < baseSetsByDay.Count; day++)
            {
                var asked = Periodization.ForWeek(
                    block.Model,
                    weekOfBlock,
                    block.RepsMin ?? goalPrescription.RepRangeMin,
                    block.RepsMax ?? goalPrescription.RepRangeMax,
                    goalPrescription.TargetRir,
                    baseSetsByDay[day]);
                if (asked.IsDeload)
                {
                    continue;
                }

                var now = DateTime.UnixEpoch.AddDays(7 * week + 1 + 3 * day);
                // Bez popusta je propis za pravila jedna serija, a vežbač ih radi sve.
                var prescription = new LoadPrescription(
                    asked.RepRangeMin, asked.RepRangeMax, asked.TargetRir, allowance ? asked.Sets : 1);
                var knownKg = OneRepMaxBaseline.Select(
                    records, now, TrainingConstants.OneRepMaxLookbackDays, allowStaleFallback: true)!.Value;
                var loadKg = last[day] is { } done
                    ? NextWeekLoad.For(
                        done.LiftedKg, done.ProgressionKg, trained[day].Peek(), prescription, false, knownKg, stepKg, bodyweightKg)!.Value
                    : StartingLoad.FromOneRepMax(Calculator, knownKg, prescription, bodyweightKg, stepKg)!.Value;

                if (weekOfBlock == 1 && day == 0 && index % plan.Count == 0)
                {
                    starts.Add(loadKg);
                }

                var whole = prescription with { Sets = asked.Sets };
                var sets = lifter?.Invoke(week, loadKg, whole) ?? Logged(habit, loadKg, whole, stepKg, bodyweightKg);
                var loadedFor = prescription with { Sets = SetFatigue.SetsBehindTheLoad(prescription, trained[day]) };
                var undisputedKg = OneRepMaxBaseline.SelectUndisputed(
                    records, now, TrainingConstants.OneRepMaxLookbackDays, allowStaleFallback: true);
                if (PlanningMaximum.From(Calculator, sets, loadedFor, undisputedKg, stepKg) is { } planningKg)
                {
                    records.Add(new OneRepMaxSample(Math.Round(planningKg, 2), OneRepMaxSource.Estimated, now));
                }

                var working = WorkingLoad.Select(sets)!;
                last[day] = (
                    working.ReferenceWeightKg,
                    new ProgressionEngine().ComputeNext(
                        working.ReferenceWeightKg, working.WorkingSets, asked.TargetRir, asked.RepRangeMin, asked.RepRangeMax,
                        stepKg, bodyweightKg, GoalPrescriptions.StepsLoadAtTopOfRange(block.Goal)).NextWeightKg);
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
