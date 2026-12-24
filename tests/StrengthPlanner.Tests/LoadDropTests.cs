using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;

namespace StrengthPlanner.Tests;

/// <summary>Zašto je sledeća težina manja od podignute, redom kojim odlučuje <see cref="NextWeekLoad.For"/>.</summary>
public class LoadDropTests
{
    [Theory]
    // Bez pada nema šta da se objasni, ni pred deload.
    [InlineData(100, 100, null, 8, 1, true, null)]
    [InlineData(102.5, 102.5, 105.0, 6, 1, false, null)]
    // Deload ima prednost nad svim ostalim.
    [InlineData(90, 97.5, 100.0, 10, 3, true, LoadDropCause.Deload)]
    // Iz današnje procene težina ne bi pala, pa je razlog to što nije uzeta - i kad je propis lakši.
    [InlineData(90, 102.5, 100.0, 6, 1, false, LoadDropCause.UnconfirmedRecord)]
    [InlineData(90, 97.5, 100.0, 10, 1, false, LoadDropCause.UnconfirmedRecord)]
    // Pala bi i iz nje, ali mnogo manje: 60 pa 2.5 kg, a ne 57.5, nije zbog kraćih serija.
    [InlineData(5, 90, 95.0, 8, 0, false, LoadDropCause.UnconfirmedRecord)]
    // Pala bi i iz nje, bar koliko i ovako: izostavljena procena nije razlog.
    [InlineData(90, 90, 90.0, 6, 1, false, LoadDropCause.HarderThanPlanned)]
    [InlineData(90, 102.5, 95.0, 10, 1, false, LoadDropCause.LighterPrescription)]
    // Više ponavljanja ili veća rezerva spušta težinu ispod onoga što je progresija tražila.
    [InlineData(95, 102.5, null, 10, 1, false, LoadDropCause.LighterPrescription)]
    [InlineData(95, 97.5, null, 8, 2, false, LoadDropCause.LighterPrescription)]
    // Progresija je već tražila isto: propis nije spustio ništa.
    [InlineData(95, 95, null, 10, 1, false, LoadDropCause.HarderThanPlanned)]
    // Isti ili teži propis: sudi trening.
    [InlineData(97.5, 97.5, null, 8, 1, false, LoadDropCause.HarderThanPlanned)]
    [InlineData(85, 90, null, 6, 1, false, LoadDropCause.HarderThanPlanned)]
    // Nijedno pravilo ga sigurno ne objašnjava: bolje bez rečenice.
    [InlineData(97.5, 102.5, null, 6, 1, false, null)]
    public void Explain_NamesTheRuleThatLoweredTheLoad(
        double nextKg,
        double progressionKg,
        double? nextFromTodayKg,
        int nextRepMin,
        int nextRir,
        bool nextIsDeload,
        LoadDropCause? expected)
    {
        var cause = LoadDrop.Explain(
            100m,
            (decimal)nextKg,
            (decimal)progressionKg,
            (decimal?)nextFromTodayKg,
            2.5m,
            new LoadPrescription(8, 12, 1, 1),
            new LoadPrescription(nextRepMin, nextRepMin + 4, nextRir, 1),
            nextIsDeload);

        Assert.Equal(expected, cause);
    }

    /// <summary>81 kg na koraku od 2.5 se vraća na 80 i posle treninga po planu, pod svakim propisom.</summary>
    [Theory]
    [InlineData(8, 1, null)]
    [InlineData(10, 1, null)]
    [InlineData(6, 1, 82.5)]
    public void Explain_ADropSmallerThanAStep_IsRounding(int nextRepMin, int nextRir, double? nextFromTodayKg)
    {
        Assert.Null(LoadDrop.Explain(
            81m,
            80m,
            80m,
            (decimal?)nextFromTodayKg,
            2.5m,
            new LoadPrescription(8, 12, 1, 1),
            new LoadPrescription(nextRepMin, nextRepMin + 4, nextRir, 1),
            nextIsDeload: false));
    }

    [Fact]
    public void Explain_WithoutANextLoad_HasNoCause()
    {
        var prescription = new LoadPrescription(8, 12, 1, 1);

        Assert.Null(LoadDrop.Explain(100m, null, 97.5m, null, 2.5m, prescription, prescription, nextIsDeload: true));
    }

    /// <summary>
    /// Cela mreža prava pravila: uzrok koji se navede mora stvarno da je spustio težinu. Dve ranije verzije su
    /// pogađale iz veličine pada i tvrdile neistinu na slučajevima koje niko nije napisao kao primer (pregled #186).
    /// </summary>
    [Theory]
    [InlineData(2.5)]
    [InlineData(5)]
    [InlineData(10)]
    public void Explain_OverTheRealRules_NeverNamesACauseThatChangedNothing(double step)
    {
        var stepKg = (decimal)step;
        var now = new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc);
        var engine = new ProgressionEngine();
        var calculator = new E1RmCalculator();
        LoadPrescription[] prescriptions = [new(8, 12, 2, 1), new(8, 12, 1, 1), new(6, 10, 1, 1), new(3, 6, 3, 1), new(3, 6, 2, 1), new(10, 12, 1, 1)];
        decimal[] loads = [37.5m, 41m, 60m, 81m, 90m, 100m, 120m];
        decimal[] olderShares = [0.8m, 0.93m, 0.97m, 1.02m];
        var seen = new HashSet<LoadDropCause>();

        foreach (var current in prescriptions)
        foreach (var next in prescriptions)
        foreach (var loadKg in loads)
        foreach (var older in olderShares)
        for (var firstReps = 1; firstReps <= 12; firstReps++)
        for (var rir = 0; rir <= 3; rir++)
        {
            var today = calculator.EstimateOneRepMax(loadKg, firstReps, rir);
            var progressionKg = engine.ComputeNext(
                loadKg,
                [new WorkingSet(firstReps, rir, rir == 0), new WorkingSet(Math.Max(1, firstReps - 3), rir, rir == 0)],
                current.TargetRir,
                current.RepRangeMin,
                current.RepRangeMax,
                stepKg).NextWeightKg;
            var baseline = OneRepMaxBaseline.Select(
                [
                    new OneRepMaxSample(today * older * 0.99m, OneRepMaxSource.Estimated, now.AddDays(-14)),
                    new OneRepMaxSample(today * older, OneRepMaxSource.Estimated, now.AddDays(-7)),
                    new OneRepMaxSample(today, OneRepMaxSource.Estimated, now)
                ],
                now,
                TrainingConstants.OneRepMaxLookbackDays,
                allowStaleFallback: false);
            decimal? From(decimal? maximum, LoadPrescription asked) =>
                NextWeekLoad.For(loadKg, progressionKg, current, asked, false, maximum, stepKg);
            var nextKg = From(baseline, next)!.Value;
            var fromTodayKg = baseline < today ? From(today, next) : null;

            var cause = LoadDrop.Explain(loadKg, nextKg, progressionKg, fromTodayKg, stepKg, current, next, false);
            if (cause is null)
            {
                continue;
            }

            seen.Add(cause.Value);
            var context = $"{cause}: {loadKg} x {firstReps}@{rir}, {current} -> {next}, older {older}, next {nextKg}";
            Assert.True(loadKg - nextKg >= stepKg, context);
            switch (cause)
            {
                case LoadDropCause.UnconfirmedRecord:
                    Assert.True(baseline < today && From(today, next) - nextKg > loadKg - From(today, next), context);
                    break;
                case LoadDropCause.LighterPrescription:
                    Assert.True(
                        next.RepRangeMin + next.TargetRir > current.RepRangeMin + current.TargetRir
                        && (fromTodayKg ?? nextKg) < progressionKg,
                        context);
                    break;
                case LoadDropCause.HarderThanPlanned:
                    // Prosek serija je ispod dna opsega na ciljnoj rezervi, ili bar ispod cilja.
                    Assert.True(loadKg - progressionKg >= stepKg, context);
                    Assert.True(
                        (firstReps + rir + Math.Max(1, firstReps - 3) + rir) / 2m < current.RepRangeMax + current.TargetRir,
                        context);
                    break;
            }
        }

        Assert.Equal(3, seen.Count);
    }
}
