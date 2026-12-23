using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;

namespace StrengthPlanner.Tests;

/// <summary>Zašto je sledeća težina manja od podignute, redom kojim odlučuje <see cref="NextWeekLoad.For"/>.</summary>
public class LoadDropTests
{
    private static readonly LoadPrescription Current = new(8, 12, 1);

    [Theory]
    // Bez pada nema šta da se objasni, ni pred deload.
    [InlineData(0, 100, false, 8, 1, true, null)]
    [InlineData(2.5, 102.5, true, 6, 1, false, null)]
    // Deload ima prednost nad svim ostalim.
    [InlineData(-10, 97.5, true, 10, 3, true, LoadDropCause.Deload)]
    // Drugi propis, a današnja procena nije uzeta.
    [InlineData(-10, 102.5, true, 6, 1, false, LoadDropCause.UnconfirmedRecord)]
    [InlineData(-10, 97.5, true, 10, 1, false, LoadDropCause.UnconfirmedRecord)]
    // Isti propis maksimum ne čita, pa izostavljena procena tu nije razlog.
    [InlineData(-2.5, 97.5, true, 8, 1, false, LoadDropCause.HarderThanPlanned)]
    // Više ponavljanja ili veća rezerva: ista težina ih ne bi ostavila.
    [InlineData(-5, 102.5, false, 10, 1, false, LoadDropCause.LighterPrescription)]
    [InlineData(-5, 97.5, false, 8, 2, false, LoadDropCause.LighterPrescription)]
    // Teži propis, iz današnje procene: pad je i ispod onoga što je progresija tražila, a razlog je trening.
    [InlineData(-15, 90, false, 6, 1, false, LoadDropCause.HarderThanPlanned)]
    // Manje od koraka je zaokruživanje, a ne težak trening.
    [InlineData(-1, 99, false, 8, 1, false, null)]
    // Nijedno pravilo ga sigurno ne objašnjava: bolje bez rečenice.
    [InlineData(-2.5, 102.5, false, 6, 1, false, null)]
    public void Explain_NamesTheRuleThatLoweredTheLoad(
        double changeKg,
        double progressionKg,
        bool recordHeldBack,
        int nextRepMin,
        int nextRir,
        bool nextIsDeload,
        LoadDropCause? expected)
    {
        var cause = LoadDrop.Explain(
            (decimal)changeKg,
            100m,
            (decimal)progressionKg,
            2.5m,
            recordHeldBack,
            Current,
            new LoadPrescription(nextRepMin, nextRepMin + 4, nextRir),
            nextIsDeload);

        Assert.Equal(expected, cause);
    }

    /// <summary>
    /// Slučaj iz pregleda #186, kroz prava pravila: druga nedelja linearnog bloka (8-12 uz RIR 2), sledeća 8-12 uz
    /// RIR 1. Rekord 120 x 3 se uzima za osnovu, pa krivac nisu ranije procene, nego serija kraća od propisa. Sa
    /// starijim procenama daleko ispod, isti trening ima drugi razlog.
    /// </summary>
    [Theory]
    [InlineData(131, 130, LoadDropCause.HarderThanPlanned)]
    [InlineData(110, 108, LoadDropCause.UnconfirmedRecord)]
    public void Explain_ReadsWhetherTodaysEstimateWasPlannedFrom(double older, double oldest, LoadDropCause expected)
    {
        var now = new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc);
        var current = new LoadPrescription(8, 12, 2);
        var next = new LoadPrescription(8, 12, 1);
        const decimal today = 136m;
        var baseline = OneRepMaxBaseline.Select(
            [
                new OneRepMaxSample((decimal)oldest, OneRepMaxSource.Estimated, now.AddDays(-14)),
                new OneRepMaxSample((decimal)older, OneRepMaxSource.Estimated, now.AddDays(-7)),
                new OneRepMaxSample(today, OneRepMaxSource.Estimated, now)
            ],
            now,
            TrainingConstants.OneRepMaxLookbackDays,
            allowStaleFallback: false);
        var nextKg = NextWeekLoad.For(120m, 107.5m, current, next, false, baseline, 2.5m);

        Assert.True(nextKg < 107.5m);
        Assert.Equal(
            expected,
            LoadDrop.Explain(nextKg - 120m, 120m, 107.5m, 2.5m, baseline < today, current, next, false));
    }

    [Fact]
    public void Explain_AnUnknownChange_HasNoCause()
    {
        Assert.Null(LoadDrop.Explain(null, 100m, 97.5m, 2.5m, true, Current, Current, nextIsDeload: true));
    }
}
