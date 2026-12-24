// Koliko serija ide do otkaza sa popustom za broj serija i bez njega, kroz godinu dana blokova.
// Pravila su prava (ProgressionEngine, NextWeekLoad, StartingLoad, OneRepMaxBaseline, Periodization). Vežbač je model:
// napreduje 0,25% nedeljno, dnevna snaga mu koleba 2%, a svaka serija ga košta 1 do 3%. Staje na ciljnom RIR-u, osim
// ispod dna opsega, gde ide do otkaza.
//
//   dotnet run -c Release --project docs/simulations/set_fatigue
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;

Console.OutputEncoding = System.Text.Encoding.UTF8;
var calculator = new E1RmCalculator();
var engine = new ProgressionEngine();

(string Name, decimal Step, int From, int To, int By)[] gear =
    [("šipka 2,5", 2.5m, 50, 200, 6), ("mašina 5", 5m, 30, 120, 4), ("bučica 2", 2m, 8, 50, 2)];
(Goal Goal, PeriodizationModel Model)[] blocks =
[
    (Goal.Hypertrophy, PeriodizationModel.Flat),
    (Goal.Hypertrophy, PeriodizationModel.LinearRising),
    (Goal.Hypertrophy, PeriodizationModel.Inverse),
    (Goal.Strength, PeriodizationModel.LinearRising)
];
int[] setCounts = [3, 4, 6];

Console.WriteLine("% serija do otkaza / % serija ispod dna opsega / prosečna rezerva minus cilj / prosečna težina u % maksimuma");
foreach (var drop in new[] { 0.01, 0.02, 0.03 })
foreach (var (goal, model) in blocks)
{
    Console.WriteLine($"\n{goal} {model}, serija košta {drop:P0}");
    Console.WriteLine($"  {"",-16}" + string.Join("  ", gear.SelectMany(item => setCounts.Select(sets => $"{item.Name} {sets}s".PadRight(16)))));

    foreach (var allowance in new[] { false, true })
    {
        Console.WriteLine($"  {(allowance ? "sa popustom" : "bez popusta"),-16}" + string.Join("  ", gear.SelectMany(item =>
            setCounts.Select(sets => Year(goal, model, sets, item.Step, item.From, item.To, item.By, allowance, drop).PadRight(16)))));
    }
}

string Year(
    Goal goal, PeriodizationModel model, int baseSets, decimal stepKg, int from, int to, int by, bool allowance, double drop)
{
    const double WeeklyGain = 1.0025;
    const double DailyNoise = 0.02;
    var random = new Random(7);
    var (repsMin, repsMax) = goal == Goal.Strength ? (3, 6) : (8, 12);
    var targetRir = GoalPrescriptions.ForGoal(goal).TargetRir;
    int total = 0, failed = 0, belowFloor = 0;
    double reserve = 0, relativeLoad = 0;

    for (var startKg = from; startKg <= to; startKg += by)
    {
        var records = new List<OneRepMaxSample> { new(startKg, OneRepMaxSource.Estimated, DateTime.UnixEpoch) };

        for (var week = 0; week < 48;)
        {
            (decimal LiftedKg, decimal ProgressionKg, LoadPrescription Prescription)? last = null;
            var trained = new Stack<LoadPrescription>();

            for (var weekOfBlock = 1; weekOfBlock <= Periodization.DurationWeeks(model); weekOfBlock++, week++)
            {
                var asked = Periodization.ForWeek(
                    model, ExperienceLevel.Intermediate, weekOfBlock, repsMin, repsMax, targetRir, baseSets);
                if (asked.IsDeload)
                {
                    continue;
                }

                // Bez popusta: pravilo dobija jednu seriju, a vežbač ih radi sve.
                var prescription = new LoadPrescription(
                    asked.RepRangeMin, asked.RepRangeMax, asked.TargetRir, allowance ? asked.Sets : 1);
                var now = DateTime.UnixEpoch.AddDays(7 * week + 1);
                var maximumKg = OneRepMaxBaseline.Select(
                    records, now, TrainingConstants.OneRepMaxLookbackDays, allowStaleFallback: true)!.Value;
                var loadKg = last is { } done
                    ? NextWeekLoad.For(
                        done.LiftedKg, done.ProgressionKg, done.Prescription, prescription, false, maximumKg, stepKg)!.Value
                    : StartingLoad.FromOneRepMax(calculator, maximumKg, prescription, 0m, stepKg)!.Value;

                var strengthKg = startKg * Math.Pow(WeeklyGain, week);
                var todayKg = strengthKg * (1 + DailyNoise * Gaussian(random));
                var sets = new List<LoggedSet>();

                for (var set = 0; set < asked.Sets; set++)
                {
                    var capacity = Math.Max(1, (int)Math.Floor(30 * (todayKg * Math.Pow(1 - drop, set) / (double)loadKg - 1) + 1e-9));
                    var reps = Math.Min(asked.RepRangeMax, Math.Max(capacity - asked.TargetRir, Math.Min(asked.RepRangeMin, capacity)));
                    var left = Math.Min(5, capacity - reps);
                    sets.Add(new LoggedSet(loadKg, reps, left));

                    total++;
                    failed += capacity == reps ? 1 : 0;
                    belowFloor += reps < asked.RepRangeMin ? 1 : 0;
                    reserve += left - asked.TargetRir;
                    relativeLoad += (double)loadKg / strengthKg;
                }

                // Bez popusta je propis jedna serija, a procena je obična, kao pre ove izmene.
                var maximumAfterKg = allowance
                    ? PlanningMaximum.From(
                        calculator,
                        sets,
                        prescription with { Sets = SetFatigue.SetsBehindTheLoad(prescription, trained) },
                        OneRepMaxBaseline.SelectUndisputed(
                            records, now, TrainingConstants.OneRepMaxLookbackDays, allowStaleFallback: true),
                        stepKg)
                    : calculator.BestEstimate(sets);
                if (maximumAfterKg is { } estimateKg)
                {
                    records.Add(new OneRepMaxSample(Math.Round(estimateKg, 2), OneRepMaxSource.Estimated, now));
                }

                trained.Push(prescription);

                last = (
                    loadKg,
                    engine.ComputeNext(
                        loadKg,
                        sets.Select(set => new WorkingSet(set.Reps, set.Rir)).ToList(),
                        asked.TargetRir,
                        asked.RepRangeMin,
                        asked.RepRangeMax,
                        stepKg).NextWeightKg,
                    prescription);
            }
        }
    }

    return $"{100.0 * failed / total,2:F0}/{100.0 * belowFloor / total,2:F0}/{reserve / total,4:F1}/{100 * relativeLoad / total,2:F0}";
}

static double Gaussian(Random random)
{
    return Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
}
