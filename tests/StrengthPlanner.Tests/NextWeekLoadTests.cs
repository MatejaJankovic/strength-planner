using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;

namespace StrengthPlanner.Tests;

/// <summary>
/// Težina koju naredna nedelja dobija za istu vežbu.
///
/// Pravila su bila privatna u <c>SessionService</c> i netestirana, a jedna grana ih je
/// preskakala: vežba bez ijedne upisane serije je planiranu težinu prenosila nepromenjenu,
/// pa je deload nedelja dobijala 100% umesto 90%, a periodizovana nedelja težinu izvedenu
/// za tuđi rep-opseg.
/// </summary>
public class NextWeekLoadTests
{
    /// <summary>
    /// Obrnut blok: opseg raste sa 6-10 na 8-12. Korak zarađen prema dnu od 6 u sledećoj nedelji ne staje, pa se ne nosi; a
    /// slab trening spušta težinu. Sa 14 kg bi u oba slučaja ostalo šest ponavljanja do otkaza (pregled #200).
    /// </summary>
    [Theory]
    [InlineData(12, 14, 10, 2, 12)]
    [InlineData(14, 14, 6, 0, 12)]
    public void WhenTheFloorRises_AnEarnedStepIsNotCarried(
        decimal liftedKg, decimal progressionKg, int reps, int rir, decimal expectedKg)
    {
        var load = NextWeekLoad.For(
            referenceWeightKg: liftedKg,
            progressionWeightKg: progressionKg,
            current: new LoadPrescription(6, 10, 1, 1),
            next: new LoadPrescription(8, 12, 1, 1),
            nextIsDeload: false,
            oneRepMaxKg: new E1RmCalculator().EstimateOneRepMax(liftedKg, reps, rir),
            weightStepKg: 2m);

        Assert.Equal(expectedKg, load);
    }

    /// <summary>
    /// Korak koji su ponavljanja preko 12 zaradila ostaje i kad je maksimum na zapisu stariji i niži: serija od 17 ga ne upisuje.
    /// </summary>
    [Fact]
    public void AnEarnedStep_IsNotTakenBackByAnOlderMaximum()
    {
        var load = NextWeekLoad.For(
            referenceWeightKg: 8m,
            progressionWeightKg: 10m,
            current: new LoadPrescription(8, 12, 2, 1),
            next: new LoadPrescription(8, 12, 1, 1),
            nextIsDeload: false,
            oneRepMaxKg: 10.4m,
            weightStepKg: 2m);

        Assert.Equal(10m, load);
    }

    /// <summary>
    /// Laka bučica kroz linearan blok hipertrofije, vežbač radi tačno propis. Dve nedelje po 12 ponavljanja sa 8 kg nisu
    /// zaradile korak od 25%, a treća nedelja je zbog drugog ciljnog RIR-a uzimala težinu iz maksimuma i zaokruživala
    /// 9,03 na 10 (pregled #200). Šipka od 60 kg dobija svoje korake, jer ih procena i dozvoljava.
    /// </summary>
    [Theory]
    [InlineData(8, 2, 12, 2, 8)]
    [InlineData(20, 5, 12, 2, 20)]
    [InlineData(60, 2.5, 12, 2, 67.5)]
    public void ALightLoad_DoesNotGetAnUnearnedStepFromTheMaximum(
        decimal liftedKg, decimal stepKg, int reps, int rir, decimal expectedKg)
    {
        var maximum = new E1RmCalculator().EstimateOneRepMax(liftedKg, reps, rir);

        var load = NextWeekLoad.For(
            referenceWeightKg: liftedKg,
            progressionWeightKg: liftedKg,
            current: new LoadPrescription(8, 12, 2, 1),
            next: new LoadPrescription(8, 12, 1, 1),
            nextIsDeload: false,
            oneRepMaxKg: maximum,
            weightStepKg: stepKg);

        Assert.Equal(expectedKg, load);
    }

    /// <summary>
    /// Ko uradi tačno traženo, sledeće nedelje može da dostigne dno opsega. Svaki ponuđeni model sa dva cilja, svaki broj
    /// ponavljanja iz opsega uz ciljni RIR, svaka težina od jednog koraka do 80 kg. Iznad Epley granice procene nema, pa
    /// se ti opsezi ne proveravaju; ugrađeni blokovi ih više nemaju. Izuzet je i uzak propis koji se ponavlja (5x5 pa 5x5):
    /// tamo korak nosi rezerva, i na lakom tegu je to poznato ograničenje samog propisa (<see cref="ProgressionEngine"/>).
    /// </summary>
    [Theory]
    [InlineData(PeriodizationModel.LinearRising, 1)]
    [InlineData(PeriodizationModel.LinearRising, 2)]
    [InlineData(PeriodizationModel.LinearRising, 2.5)]
    [InlineData(PeriodizationModel.LinearRising, 5)]
    [InlineData(PeriodizationModel.Inverse, 2)]
    [InlineData(PeriodizationModel.Inverse, 2.5)]
    [InlineData(PeriodizationModel.Inverse, 5)]
    public void AfterASessionDoneAsPrescribed_TheNextFloorIsWithinReach(PeriodizationModel model, decimal stepKg)
    {
        // Osnovni opsezi: hipertrofija i izolacije, glavno dizanje, i 5x5 iz ličnog šablona.
        var bases = new[] { (Min: 8, Max: 12), (Min: 3, Max: 6), (Min: 5, Max: 5) };

        var calculator = new E1RmCalculator();
        var misses = new List<string>();

        foreach (var goal in new[] { Goal.Hypertrophy, Goal.Strength })
        foreach (var range in bases)
        {
            var targetRir = GoalPrescriptions.ForGoal(goal).TargetRir;
            var weeks = Enumerable.Range(1, Periodization.DurationWeeks(model))
                .Select(week => Periodization.ForWeek(model, week, range.Min, range.Max, targetRir, 4))
                .Where(week => !week.IsDeload)
                .Select(week => new LoadPrescription(week.RepRangeMin, week.RepRangeMax, week.TargetRir, week.Sets))
                .ToList();

            foreach (var (current, next) in weeks.Zip(weeks.Skip(1)).Where(pair =>
                         !(pair.First.Matches(pair.Second)
                           && StepAbsorption.IsNarrow(pair.First.RepRangeMin, pair.First.RepRangeMax, pair.First.TargetRir))))
            for (var loadKg = stepKg; loadKg <= 80m; loadKg += stepKg)
            for (var reps = current.RepRangeMin; reps <= current.RepRangeMax; reps++)
            {
                var logged = Enumerable.Repeat(new LoggedSet(loadKg, reps, current.TargetRir), current.Sets).ToList();
                var progression = new ProgressionEngine().ComputeNext(
                    loadKg, logged.Select(set => set.ToWorkingSet()).ToList(), current.TargetRir, current.RepRangeMin, current.RepRangeMax, stepKg);
                var maximum = calculator.BestPlanningEstimate(logged, current.Sets)!.Value;
                var nextKg = NextWeekLoad.For(
                    loadKg, progression.NextWeightKg, current, next, false, Math.Round(maximum, 2), stepKg)!.Value;

                // Jedan korak je najmanje što vežba ima, pa ispod njega nema šta da se skine.
                if (nextKg > stepKg && nextKg * (1 + next.RepRangeMin / 30m) > maximum + 0.02m)
                {
                    misses.Add($"{goal} {loadKg} kg x {reps}: {current} -> {next} daje {nextKg} kg");
                }

                // Ni popust za broj serija ni zaokruživanje ne spuštaju težinu kad sledeća nedelja ne traži više.
                if (nextKg < loadKg
                    && next.Sets <= current.Sets
                    && next.RepRangeMin <= current.RepRangeMin
                    && next.RepRangeMin + next.TargetRir <= current.RepRangeMin + current.TargetRir)
                {
                    misses.Add($"{goal} {loadKg} kg x {reps}: {current} -> {next} pada na {nextKg} kg");
                }
            }
        }

        Assert.True(misses.Count == 0, string.Join(Environment.NewLine, misses.Take(10)) + $" (ukupno {misses.Count})");
    }

    /// <summary>
    /// 75 kg x 8 uz RIR 2 u sve četiri serije je maksimum za planiranje od 103,09, i on za 8 uz RIR 1 daje 76,9: ostaje 75. Ko se
    /// umorio (RIR 2, 1, 0, 0) ima maksimum od 100 iz prve serije, a za četiri serije to je 74,6, dakle 72,5.
    /// </summary>
    [Theory]
    [InlineData(103.09, 75, 75)]
    [InlineData(100, 72.5, 72.5)]
    public void ALoadDoneAsPlannedInEverySet_StaysAndATiringOneGoesDown(
        decimal maximumKg, decimal progressionKg, decimal expectedKg)
    {
        var load = NextWeekLoad.For(
            referenceWeightKg: 75m,
            progressionWeightKg: progressionKg,
            current: new LoadPrescription(8, 12, 2, 4),
            next: new LoadPrescription(8, 12, 1, 4),
            nextIsDeload: false,
            oneRepMaxKg: maximumKg,
            weightStepKg: 2.5m);

        Assert.Equal(expectedKg, load);
    }

    /// <summary>
    /// Isti propis sa serijom više je i dalje isti propis: važi ono što je progresija tražila, a ne račun iz maksimuma. Posle slabog
    /// treninga je tražila manje, dok bi stari maksimum od 120 kg za četiri serije dao 87,5.
    /// </summary>
    [Fact]
    public void AnotherNumberOfSets_IsStillTheSamePrescription()
    {
        var load = NextWeekLoad.For(
            referenceWeightKg: 75m,
            progressionWeightKg: 72.5m,
            current: new LoadPrescription(8, 12, 2, 3),
            next: new LoadPrescription(8, 12, 2, 4),
            nextIsDeload: false,
            oneRepMaxKg: 120m,
            weightStepKg: 2.5m);

        Assert.Equal(72.5m, load);
    }

    /// <summary>
    /// Težina između dva koraka ne pada posle treninga odrađenog kako je traženo: 32,5 kg na koraku od 5 je maksimum od 43,33,
    /// a on za 8 uz RIR 1 daje 33,3. Zaokruženo naniže bi bilo 30.
    /// </summary>
    [Theory]
    [InlineData(32.5, 5)]
    [InlineData(9, 2)]
    [InlineData(22.5, 2)]
    public void ALoadBetweenTwoSteps_DoesNotFallAfterASessionDoneAsPrescribed(decimal liftedKg, decimal stepKg)
    {
        var load = NextWeekLoad.For(
            referenceWeightKg: liftedKg,
            progressionWeightKg: liftedKg,
            current: new LoadPrescription(8, 12, 2, 1),
            next: new LoadPrescription(8, 12, 1, 1),
            nextIsDeload: false,
            oneRepMaxKg: Math.Round(new E1RmCalculator().EstimateOneRepMax(liftedKg, 8, 2), 2),
            weightStepKg: stepKg);

        Assert.Equal(liftedKg, load);
    }

    /// <summary>
    /// Vežba je preskočena u odrađenom treningu, pa planirana težina čeka sledeću nedelju, dok maksimum njeno dno dozvoljava:
    /// 16 kg za 8 ponavljanja traži 20,3. Kad je vežbač u međuvremenu uneo 15, ostaje ono što taj maksimum daje.
    /// </summary>
    [Theory]
    [InlineData(20.53, 16)]
    [InlineData(15, 10)]
    public void AnUnliftedPlannedLoad_WaitsOnlyWhileTheMaximumAllowsIt(decimal maximumKg, decimal expectedKg)
    {
        var load = NextWeekLoad.For(
            referenceWeightKg: 16m,
            progressionWeightKg: null,
            current: new LoadPrescription(8, 12, 2, 1),
            next: new LoadPrescription(8, 12, 1, 1),
            nextIsDeload: false,
            oneRepMaxKg: maximumKg,
            weightStepKg: 2m);

        Assert.Equal(expectedKg, load);
    }

    /// <summary>
    /// 5x5 nosi korak rezervom, a ona ništa ne govori o drugom propisu: 60 kg x 5 uz RIR 2 zarađuje 62,5, a sledeća nedelja
    /// obrnutog bloka traži 6 uz RIR 1. Isto i 3-4 pa 3-6: 20 kg x 4 bi sa 22 imalo manje od tri ponavljanja.
    /// </summary>
    [Theory]
    [InlineData(60, 62.5, 5, 5, 5, 2, 6, 6, 1, 2.5, 60)]
    [InlineData(20, 22, 4, 3, 4, 2, 3, 6, 2, 2, 20)]
    public void AStepFromANarrowRange_IsNotCarriedIntoAnotherPrescription(
        decimal liftedKg, decimal earnedKg, int reps, int min, int max, int rir, int nextMin, int nextMax, int nextRir,
        decimal stepKg, decimal expectedKg)
    {
        var load = NextWeekLoad.For(
            referenceWeightKg: liftedKg,
            progressionWeightKg: earnedKg,
            current: new LoadPrescription(min, max, rir, 1),
            next: new LoadPrescription(nextMin, nextMax, nextRir, 1),
            nextIsDeload: false,
            oneRepMaxKg: Math.Round(new E1RmCalculator().EstimateOneRepMax(liftedKg, reps, rir), 2),
            weightStepKg: stepKg);

        Assert.Equal(expectedKg, load);
    }

    private static readonly LoadPrescription Hypertrophy = new(8, 12, 1, 1);
    private static readonly LoadPrescription VolumeWeek = new(11, 12, 1, 1);
    private static readonly LoadPrescription IntensityWeek = new(6, 10, 1, 1);

    [Fact]
    public void Deload_TakesNinetyPercentOfTheLiftedLoad_NotOfTheProgression()
    {
        var next = NextWeekLoad.For(
            referenceWeightKg: 100m,
            progressionWeightKg: 102.5m,
            current: Hypertrophy,
            next: Hypertrophy,
            nextIsDeload: true,
            oneRepMaxKg: 140m,
            weightStepKg: 2.5m);

        Assert.Equal(90m, next);
    }

    [Fact]
    public void Deload_TakesNinetyPercentOfTheReference_WhenThereIsNoProgression()
    {
        // Referenca bez progresije je preskočena vežba: nosi planiranu težinu. Prijavljeno u
        // pregledu logike - ovde je stajala puna planirana težina, jer je grana bez serija
        // preskakala celo pravilo.
        var next = NextWeekLoad.For(
            referenceWeightKg: 100m,
            progressionWeightKg: null,
            current: Hypertrophy,
            next: Hypertrophy,
            nextIsDeload: true,
            oneRepMaxKg: null,
            weightStepKg: 2.5m);

        Assert.Equal(90m, next);
    }

    [Fact]
    public void Deload_DerivesFromTheOneRepMax_WhenNoLoadIsKnown()
    {
        // 100 / (1 + 9/30) = 76.92 -> 75 kg za propis, pa 90% = 67.5 kg.
        var next = NextWeekLoad.For(
            referenceWeightKg: null,
            progressionWeightKg: null,
            current: Hypertrophy,
            next: Hypertrophy,
            nextIsDeload: true,
            oneRepMaxKg: 100m,
            weightStepKg: 2.5m);

        Assert.Equal(67.5m, next);
    }

    [Fact]
    public void Deload_DerivesTheBaseFromTheCurrentPrescription_NotTheDeloadWeeks()
    {
        // Preskočena vežba u nedelji volumene (11-12 @RIR1) pred deload koji vraća osnovni
        // opseg (8-12 @RIR1): baza je težina za TEKUĆI propis, 100 / (1 + 12/30) = 71.43 ->
        // 70, pa 90% = 63 -> 62.5 kg. Da se uzimao propis deload nedelje, izašlo bi 67.5.
        var next = NextWeekLoad.For(
            referenceWeightKg: null,
            progressionWeightKg: null,
            current: VolumeWeek,
            next: Hypertrophy,
            nextIsDeload: true,
            oneRepMaxKg: 100m,
            weightStepKg: 2.5m);

        Assert.Equal(62.5m, next);
    }

    [Fact]
    public void SamePrescription_UsesTheProgression()
    {
        var next = NextWeekLoad.For(100m, 102.5m, Hypertrophy, Hypertrophy, false, 140m, 2.5m);

        Assert.Equal(102.5m, next);
    }

    [Fact]
    public void SamePrescription_CarriesTheReference_WhenThereIsNoProgression()
    {
        var next = NextWeekLoad.For(100m, null, Hypertrophy, Hypertrophy, false, null, 2.5m);

        Assert.Equal(100m, next);
    }

    [Fact]
    public void SamePrescription_DerivesFromTheOneRepMax_WhenTheWeekHasNoLoadAtAll()
    {
        var next = NextWeekLoad.For(null, null, Hypertrophy, Hypertrophy, false, 100m, 2.5m);

        Assert.Equal(75m, next);
    }

    [Fact]
    public void DifferentPrescription_RecomputesFromTheOneRepMax()
    {
        // 208 / (1 + 12/30) = 148.57 -> 147.5 kg za 11-12 @RIR1.
        var next = NextWeekLoad.For(160m, 162.5m, Hypertrophy, VolumeWeek, false, 208m, 2.5m);

        Assert.Equal(147.5m, next);
    }

    [Fact]
    public void DifferentPrescription_ConvertsThroughTheImpliedMax_WhenThereIsNoEstimate()
    {
        // Preskočena vežba u nedelji volumena (11-12 @RIR1) na 80 kg: implicitni maksimum je
        // 80 × (1 + 12/30) = 112 kg, a za 8-12 @RIR1 to daje 112 / 1.3 = 86.15 -> 85 kg.
        // Nošenje istih 80 kg u drugi rep-opseg je jedino što je sigurno pogrešno.
        var next = NextWeekLoad.For(80m, null, VolumeWeek, Hypertrophy, false, null, 2.5m);

        Assert.Equal(85m, next);
    }

    [Fact]
    public void DifferentPrescription_UsesTheProgressionAsTheImpliedBase_WhenLogsExist()
    {
        // Odrađena nedelja volumena: progresija je dala 82.5 kg, pa implicitni maksimum
        // 82.5 × 1.4 = 115.5 i za 6-10 @RIR1 115.5 / (1 + 7/30) = 93.65 -> 92.5 kg.
        var next = NextWeekLoad.For(80m, 82.5m, VolumeWeek, IntensityWeek, false, null, 2.5m);

        Assert.Equal(92.5m, next);
    }

    [Fact]
    public void ReturnsNull_WhenNothingAboutTheExerciseIsKnown()
    {
        Assert.Null(NextWeekLoad.For(null, null, Hypertrophy, VolumeWeek, false, null, 2.5m));
        Assert.Null(NextWeekLoad.For(null, null, Hypertrophy, Hypertrophy, true, null, 2.5m));
    }

    [Theory]
    // Deload nosi 90% prethodne težine, pa deljenje tim faktorom vraća polaznu.
    [InlineData(90.0, 2.5, 100.0)]
    [InlineData(145.0, 2.5, 160.0)]
    // Na grubom koraku deljenje nije tačan inverz: 50 / 0.9 = 55.6, a zaokruživanje na
    // najbliži korak od 10 kg dalo bi 60 - težinu koja nikada nije podignuta.
    [InlineData(50.0, 10.0, 50.0)]
    [InlineData(90.0, 10.0, 100.0)]
    [InlineData(20.0, 0.5, 22.0)]
    public void UndoDeload_RestoresTheLoadTheDeloadWasDerivedFrom(
        double deloadKg,
        double stepKg,
        double expectedKg)
    {
        Assert.Equal(
            (decimal)expectedKg,
            NextWeekLoad.UndoDeload((decimal)deloadKg, (decimal)stepKg));
    }

    [Fact]
    public void UndoDeload_IsNull_WhenTheDeloadWeekHasNoLoad()
    {
        Assert.Null(NextWeekLoad.UndoDeload(null, 2.5m));
    }

    [Theory]
    [InlineData(100.0, 102.5, 2.5)]
    [InlineData(100.0, 90.0, -10.0)]
    [InlineData(100.0, 100.0, 0.0)]
    public void ChangeKg_ComparesTheProposalWithWhatWasLifted(
        double referenceKg,
        double nextKg,
        double expectedKg)
    {
        Assert.Equal(
            (decimal)expectedKg,
            NextWeekLoad.ChangeKg((decimal)referenceKg, (decimal)nextKg));
    }

    [Fact]
    public void ChangeKg_IsNull_WhenEitherSideIsUnknown()
    {
        Assert.Null(NextWeekLoad.ChangeKg(null, 100m));
        Assert.Null(NextWeekLoad.ChangeKg(100m, null));
    }
}
