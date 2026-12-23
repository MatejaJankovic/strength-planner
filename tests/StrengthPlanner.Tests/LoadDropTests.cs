using StrengthPlanner.Domain.Algorithms;

namespace StrengthPlanner.Tests;

/// <summary>Zašto je sledeća težina manja od podignute, redom kojim odlučuje <see cref="NextWeekLoad.For"/>.</summary>
public class LoadDropTests
{
    private static readonly LoadPrescription Current = new(8, 12, 1);

    [Theory]
    // Bez pada nema šta da se objasni, ni pred deload.
    [InlineData(0, 100, 8, 1, true, null)]
    [InlineData(2.5, 102.5, 8, 1, false, null)]
    // Deload ima prednost nad svim ostalim.
    [InlineData(-10, 97.5, 10, 3, true, LoadDropCause.Deload)]
    // Više ponavljanja ili veća rezerva: ista težina ih ne bi ostavila.
    [InlineData(-5, 102.5, 10, 1, false, LoadDropCause.LighterPrescription)]
    [InlineData(-5, 97.5, 8, 2, false, LoadDropCause.LighterPrescription)]
    // Isti ili teži propis: sudi trening.
    [InlineData(-2.5, 97.5, 8, 1, false, LoadDropCause.HarderThanPlanned)]
    [InlineData(-2.5, 97.5, 6, 1, false, LoadDropCause.HarderThanPlanned)]
    [InlineData(-2.5, 95, 6, 1, false, LoadDropCause.HarderThanPlanned)]
    // Predlog je niži i od onoga što je težak trening tražio: ostatak nosi maksimum na zapisu.
    [InlineData(-57.5, 90, 6, 1, false, LoadDropCause.RecentEstimates)]
    // Trening je bio po planu, a težina ipak pada: predlog drže ranije procene.
    [InlineData(-2.5, 102.5, 6, 1, false, LoadDropCause.RecentEstimates)]
    [InlineData(-2.5, 100, 6, 1, false, LoadDropCause.RecentEstimates)]
    public void Explain_NamesTheRuleThatLoweredTheLoad(
        double changeKg,
        double progressionKg,
        int nextRepMin,
        int nextRir,
        bool nextIsDeload,
        LoadDropCause? expected)
    {
        var cause = LoadDrop.Explain(
            (decimal)changeKg,
            100m,
            (decimal)progressionKg,
            Current,
            new LoadPrescription(nextRepMin, nextRepMin + 4, nextRir),
            nextIsDeload);

        Assert.Equal(expected, cause);
    }

    [Fact]
    public void Explain_AnUnknownChange_HasNoCause()
    {
        Assert.Null(LoadDrop.Explain(null, 100m, 97.5m, Current, Current, nextIsDeload: true));
    }
}
