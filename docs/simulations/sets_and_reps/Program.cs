// Measures how many sets and repetitions the built-in templates hand to a lifter, after balancing, and what each
// variant in docs/features/sets-and-reps-analysis.md would change. It calls the real domain rules; variants.patch only
// turns the constants into settings. Run it in a copy, never in the working tree:
//
//   git worktree add ../measure && cd ../measure && git apply docs/simulations/sets_and_reps/variants.patch
//   dotnet run -c Release --project docs/simulations/sets_and_reps/measure.csproj -- owner|why|plan|combo|muscles|window|reps
//
// Without an argument it prints every variant. The patch belongs to commit ff9937d; later rules need a new one.
using StrengthPlanner.Application.Templates;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Tests;

Console.OutputEncoding = System.Text.Encoding.UTF8;

static List<Item> Items(SimulatedWeek week, PeriodizationModel model, int weekNumber)
{
    var items = new List<Item>();
    foreach (var slot in week.Slots)
    {
        var bytes = slot.Id.ToByteArray();
        var day = BitConverter.ToInt32(bytes, 0) - 1; var index = BitConverter.ToInt16(bytes, 4) - 1;
        var names = SessionComposition.MainLiftsFirst(
            SessionComposition.ForLevel(week.Template.Days[day].Exercises, ExerciseCatalog.IsCompound, week.Level, week.Goal),
            name => ExerciseCatalog.Find(name) is { } seed && GoalPrescriptions.IsStrengthLift(week.Goal, seed.Type, seed.SuitsLowReps));
        var exercise = ExerciseCatalog.Find(names[index])!;
        var settings = GoalPrescriptions.ForExercise(week.Goal, exercise.Type, exercise.SuitsLowReps);
        var prescribed = Periodization.ForWeek(model, weekNumber, settings.RepRangeMin, settings.RepRangeMax,
            GoalPrescriptions.ForGoal(week.Goal).TargetRir, ExperienceProgramming.StartingSetsPerExercise(week.Level));
        items.Add(new Item(day, week.Template.Days[day].Name, exercise.Name, exercise.Type, exercise.Equipment, slot.PrescribedSets,
            week.Allocated[slot.Id], prescribed.RepRangeMin, prescribed.RepRangeMax, prescribed.TargetRir, slot.IsMainLift));
    }
    return items;
}

static IEnumerable<(SimulatedWeek Week, PeriodizationModel Model, int Number)> Weeks(Func<ExperienceLevel, Goal, PeriodizationModel, bool> wanted)
{
    foreach (var template in WorkoutTemplateCatalog.GetAll())
    foreach (var level in Enum.GetValues<ExperienceLevel>())
    foreach (var goal in TemplateWeekSimulation.GrowthGoals)
    foreach (var model in Enum.GetValues<PeriodizationModel>())
    {
        if (!wanted(level, goal, model)) continue;
        for (var number = 1; number <= Periodization.DurationWeeks(model); number++)
        {
            if (Periodization.ForWeek(model, number, 8, 12, 1, 3).IsDeload) continue;
            yield return (TemplateWeekSimulation.Build(template, level, goal, model, number), model, number);
        }
    }
}

// 1. vlasnikov slučaj
if (args.Contains("owner"))
{
    var template = WorkoutTemplateCatalog.GetAll().Single(item => item.Key == "upper-lower");
    foreach (var model in new[] { PeriodizationModel.LinearRising, PeriodizationModel.Flat })
    for (var number = 1; number <= Periodization.DurationWeeks(model); number++)
    {
        if (Periodization.ForWeek(model, number, 8, 12, 1, 3).IsDeload) continue;
        var week = TemplateWeekSimulation.Build(template, ExperienceLevel.Advanced, Goal.Strength, model, number);
        var items = Items(week, model, number);
        Console.WriteLine($"\n== {model} nedelja {number}: {items.Sum(item => item.Sets)} serija");
        foreach (var day in items.GroupBy(item => item.Day))
            Console.WriteLine($"  {day.First().DayName} ({day.Sum(item => item.Sets)}): " + string.Join("; ", day.Select(item =>
                $"{item.Name}{(item.IsMain ? "*" : "")} {item.Sets}x{item.Min}-{item.Max}@{item.Rir} (propis {item.Prescribed})")));
        if (model == PeriodizationModel.Flat) break;
    }
    return;
}

void Report(string name)
{
    var all = Weeks((_, _, _) => true).Select(entry => (entry.Week, entry.Model, entry.Number, Items: Items(entry.Week, entry.Model, entry.Number))).ToList();
    void Line(string label, Func<(SimulatedWeek Week, PeriodizationModel Model, int Number, List<Item> Items), bool> filter)
    {
        var weeks = all.Where(filter).ToList(); var items = weeks.SelectMany(entry => entry.Items).ToList();
        var sessions = weeks.SelectMany(entry => entry.Items.GroupBy(item => item.Day).Select(day => day.Sum(item => item.Sets))).ToList();
        var below = 0; var untrainedOrBelow = 0; var pairs = 0; var gap = 0m; var overMrv = 0;
        foreach (var entry in weeks)
        {
            foreach (var seed in ExerciseCatalog.VolumeLandmarks)
            {
                var band = ExperienceProgramming.ScaleLandmarks(new VolumeLandmarkValues(seed.Mev, seed.Mav, seed.Mrv), entry.Week.Level);
                var got = entry.Week.Weekly(seed.Muscle);
                if (got < band.Mev) untrainedOrBelow++;
                if (got > band.Mrv) overMrv++;
                if (entry.Week.TargetFor(seed.Muscle) is { } target) { if (band.Mev > 0) pairs++; if (got < band.Mev) below++; gap += Math.Max(0, target.TargetSets - got); }
            }
        }
        double Share(Func<Item, bool> test) => 100.0 * items.Count(test) / items.Count;
        var iso = items.Where(item => item.Type == ExerciseType.Isolation).ToList();
        Console.WriteLine($"{name,-22}|{label,-26}|{weeks.Count,5}|{items.Count,6}|{Share(i => i.Sets <= 3),5:F0}|{Share(i => i.Sets == 4),5:F0}|{Share(i => i.Sets == 5),5:F0}|{Share(i => i.Sets >= 6),5:F0}|{items.Average(i => i.Sets),5:F2}|{sessions.Average(),6:F1}|{sessions.Max(),4}|{below,5}|{untrainedOrBelow,5}|{pairs,6}|{gap / weeks.Count,6:F1}|{overMrv,4}|{(iso.Count == 0 ? 0 : iso.Average(i => i.Sets * i.Max)),6:F0}|{(iso.Count == 0 ? 0 : iso.Max(i => i.Sets * i.Max)),5}");
    }
    Line("sve nedelje", _ => true);
    Line("napredni snaga linearni", e => e.Week.Level == ExperienceLevel.Advanced && e.Week.Goal == Goal.Strength && e.Model == PeriodizationModel.LinearRising);
    Line("napredni hiper. linearni", e => e.Week.Level == ExperienceLevel.Advanced && e.Week.Goal == Goal.Hypertrophy && e.Model == PeriodizationModel.LinearRising);
    Line("srednji snaga linearni", e => e.Week.Level == ExperienceLevel.Intermediate && e.Week.Goal == Goal.Strength && e.Model == PeriodizationModel.LinearRising);
    Line("srednji hiper. linearni", e => e.Week.Level == ExperienceLevel.Intermediate && e.Week.Goal == Goal.Hypertrophy && e.Model == PeriodizationModel.LinearRising);
    Line("pocetnik (oba) linearni", e => e.Week.Level == ExperienceLevel.Beginner && e.Model == PeriodizationModel.LinearRising);
    Line("vlasnik UL4 nap. snaga", e => e.Week.Level == ExperienceLevel.Advanced && e.Week.Goal == Goal.Strength && e.Model == PeriodizationModel.LinearRising && e.Week.Template.Key == "upper-lower");
}

if (args.Contains("reps"))
{
    var racks = new (string Name, decimal Step, decimal From, decimal To)[] { ("bucica 4-20 kg", 2, 4, 20), ("sajla 5-40 kg", 2.5m, 5, 40), ("masina 10-80 kg", 5, 10, 80) };
    foreach (var (min, max) in new[] { (10, 20), (8, 15), (10, 15), (12, 15), (12, 20), (8, 12), (8, 14), (8, 13), (7, 11), (6, 10), (9, 19), (8, 18) })
    foreach (var rir in new[] { 1, 2 })
    {
        var line = $"{min}-{max} @RIR{rir}: ";
        foreach (var rack in racks)
        {
            var loads = new List<decimal>(); for (var load = rack.From; load <= rack.To; load += rack.Step) loads.Add(load);
            var fits = loads.Count(load => StepAbsorption.FitsAtTarget(load, rack.Step, min, max, rir));
            var reps = loads.Select(load => StepAbsorption.RepsToEarnStep(load, rack.Step, min, max, rir)).ToList();
            line += $"{rack.Name}: staje {fits}/{loads.Count}, od {loads.FirstOrDefault(load => StepAbsorption.FitsAtTarget(load, rack.Step, min, max, rir))} kg, najvise ponavljanja {reps.Max()} | ";
        }
        Console.WriteLine(line + $"moze jos {100.0 * ((30 + max + rir) / (30.0 + min) - 1):F0}%");
    }
    return;
}

if (args.Contains("why"))
{
    // Odakle 5 i 6: propis (nivo + periodizacija) ili balansiranje
    var rows = Weeks((_, _, _) => true).SelectMany(entry => Items(entry.Week, entry.Model, entry.Number).Select(item => (entry.Week, entry.Model, item))).ToList();
    foreach (var level in Enum.GetValues<ExperienceLevel>())
    foreach (var goal in TemplateWeekSimulation.GrowthGoals)
    {
        var some = rows.Where(row => row.Week.Level == level && row.Week.Goal == goal && row.Model == PeriodizationModel.LinearRising).Select(row => row.item).ToList();
        var high = some.Where(item => item.Sets >= 5).ToList();
        Console.WriteLine($"{level} {goal}: {some.Count} vezbi, >=5: {high.Count} ({100.0 * high.Count / some.Count:F0}%), od toga propis vec >=5: {high.Count(i => i.Prescribed >= 5)}, balansiranje diglo: {high.Count(i => i.Prescribed < 5)}; izolacije medju njima {high.Count(i => i.Type == ExerciseType.Isolation)}; =6: {some.Count(i => i.Sets == 6)} (propis<6: {some.Count(i => i.Sets == 6 && i.Prescribed < 6)})");
    }
    return;
}

Console.WriteLine("varijanta             |grupa                     |  ned| vezbi| <=3 | =4  | =5  | =6  | pros| ser/tr| max|<MEV|<MEV0| parova|manjak|>MRV|isoPon| max");
void With(string name, int cs = 99, int ch = 99, int start = 0, bool mainWave = false, int maxSets = 6)
{
    WeeklySetAllocation.MaxSetsPerExercise = maxSets;
    TemplateWeekSimulation.IsoCapStrength = cs; TemplateWeekSimulation.IsoCapHypertrophy = ch; TemplateWeekSimulation.IsoStart = start; TemplateWeekSimulation.StrengthWaveOnlyMain = mainWave;
    if (args.Contains("plan")) Plan(name); else { Report(name); Console.WriteLine(); }
}

void Plan(string name)
{
    var template = WorkoutTemplateCatalog.GetAll().Single(item => item.Key == "upper-lower");
    Console.WriteLine($"\n#### {name}");
    foreach (var number in new[] { 1, 3, 5 })
    {
        var week = TemplateWeekSimulation.Build(template, ExperienceLevel.Advanced, Goal.Strength, PeriodizationModel.LinearRising, number);
        var items = Items(week, PeriodizationModel.LinearRising, number);
        var low = ExerciseCatalog.VolumeLandmarks.Where(seed => week.Weekly(seed.Muscle) < ExperienceProgramming.ScaleLandmarks(new VolumeLandmarkValues(seed.Mev, seed.Mav, seed.Mrv), week.Level).Mev).Select(seed => $"{seed.Muscle} {week.Weekly(seed.Muscle)}/{ExperienceProgramming.ScaleLandmarks(new VolumeLandmarkValues(seed.Mev, seed.Mav, seed.Mrv), week.Level).Mev}");
        Console.WriteLine($"ned {number}: {items.Sum(i => i.Sets)} | " + string.Join(" | ", items.GroupBy(i => i.Day).Select(d => $"{d.First().DayName} {d.Sum(i => i.Sets)}: {string.Join(" ", d.Select(i => i.Sets))}")) + " | ispod MEV: " + string.Join(", ", low));
    }
}

void Combo(string name, int cs, int ch, int min, int max)
{
    TrainingConstants.IsolationRepRangeMin = min; TrainingConstants.IsolationMaxReps = max; With(name, cs, ch);
    TrainingConstants.IsolationRepRangeMin = 10; TrainingConstants.IsolationMaxReps = 20;
}

if (args.Contains("combo"))
{
    Combo("sada", 99, 99, 10, 20); Combo("4/5 i 8-15", 4, 5, 8, 15); Combo("4/5 i 10-15", 4, 5, 10, 15); Combo("4/4 i 8-15", 4, 4, 8, 15); Combo("5/5 i 8-15", 5, 5, 8, 15); Combo("samo 8-15", 99, 99, 8, 15);
    return;
}
if (args.Contains("muscles"))
{
    // Every model: who falls below the minimum per goal, and what happens to the compounds.
    List<Item>? before = null;
    foreach (var (name, cs, ch, wave) in new[] { ("sada", 99, 99, false), ("5/5", 5, 5, false), ("5/5 bez talasa", 5, 5, true), ("4/5", 4, 5, false), ("4/4", 4, 4, false), ("3/4", 3, 4, false) })
    {
        TemplateWeekSimulation.IsoCapStrength = cs; TemplateWeekSimulation.IsoCapHypertrophy = ch; TemplateWeekSimulation.StrengthWaveOnlyMain = wave;
        var all = Weeks((_, _, _) => true).ToList();
        foreach (var goal in TemplateWeekSimulation.GrowthGoals)
        {
            var low = new Dictionary<string, int>();
            foreach (var entry in all.Where(entry => entry.Week.Goal == goal))
                foreach (var seed in ExerciseCatalog.VolumeLandmarks)
                {
                    if (entry.Week.TargetFor(seed.Muscle) is null) continue;
                    var band = ExperienceProgramming.ScaleLandmarks(new VolumeLandmarkValues(seed.Mev, seed.Mav, seed.Mrv), entry.Week.Level);
                    if (entry.Week.Weekly(seed.Muscle) < band.Mev) low[seed.Muscle] = low.GetValueOrDefault(seed.Muscle) + 1;
                }
            Console.WriteLine($"{name,-15} {goal,-12} ispod MEV {low.Values.Sum(),5}: " + string.Join(", ", low.OrderByDescending(p => p.Value).Select(p => $"{p.Key} {p.Value}")));
        }
        var now = all.SelectMany(entry => Items(entry.Week, entry.Model, entry.Number)).ToList(); before ??= now;
        var pairs = before.Zip(now).ToList();
        string Moves(Func<Item, bool> test) { var some = pairs.Where(pair => test(pair.First)).ToList(); return $"{some.Count(p => p.Second.Sets > p.First.Sets)} gore ({some.Count(p => p.Second.Sets > p.First.Sets && p.Second.Sets > p.Second.Prescribed)} iznad propisa), {some.Count(p => p.Second.Sets < p.First.Sets)} dole od {some.Count}, sa 6: {some.Count(p => p.Second.Sets == 6)}"; }
        Console.WriteLine($"{"",-15} glavna dizanja: {Moves(i => i.IsMain)} | ostale slozene: {Moves(i => !i.IsMain && i.Type == ExerciseType.Compound)}");
    }
    return;
}
if (args.Contains("window"))
{
    foreach (var (min, max) in new[] { (10, 20), (8, 15), (8, 12) })
        for (var number = 1; number <= 5; number++) { var week = Periodization.ForWeek(PeriodizationModel.LinearRising, number, min, max, 2, 4); Console.WriteLine($"{min}-{max} nedelja {number}: {week.RepRangeMin}-{week.RepRangeMax} @RIR{week.TargetRir}"); }
    return;
}

With("sada"); With("5/5", 5, 5); With("5/5 bez talasa", 5, 5, mainWave: true); With("4/5", 4, 5); With("4/4", 4, 4); With("3/4", 3, 4);

internal sealed record Item(int Day, string DayName, string Name, ExerciseType Type, string Equipment, int Prescribed, int Sets, int Min, int Max, int Rir, bool IsMain);
