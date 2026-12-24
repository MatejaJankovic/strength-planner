namespace StrengthPlanner.Domain.Algorithms;

/// <summary>One logged set with the prescription it was performed against.</summary>
/// <param name="Set">The set as the progression engine sees it.</param>
/// <param name="RepRangeMin">Floor of the prescribed rep range.</param>
/// <param name="TargetRir">Prescribed reps in reserve.</param>
/// <param name="Weight">
/// How much this set counts in the average. One for the fatigue score, which asks about
/// the week as a whole; the volume limits weigh each set by what it contributed to the
/// muscle group and by how close to failure it came, since that is the measure they learn
/// from. The parameter exists so both sides can share <b>one</b> definition of the signal:
/// they had two, and the two disagreed by two whole RIR points on the same three sets.
/// </param>
public sealed record RirSample(WorkingSet Set, int RepRangeMin, int TargetRir, decimal Weight = 1m)
{
    /// <summary>Floor of the prescribed rep range. A set done for time has none and no reserve to read.</summary>
    public int RepRangeMin { get; } = LoadPrescription.RequireRepetitions(RepRangeMin);
}

/// <summary>
/// Scores accumulated fatigue from one completed training week and decides whether the
/// next week should become a deload.
///
/// The planned deload is tied to the calendar — the last week of the block — which is a
/// guess about when fatigue will have accumulated, not a measurement of it. A lifter who
/// stalls in week two carries that fatigue for weeks; one still progressing in the last
/// week is deloaded for no reason. The calendar deload stays as a floor, but a
/// week that shows enough fatigue can now pull the next one forward.
///
/// Five signals are combined, each normalised to 0..1 and weighted. No single signal
/// can trigger a deload on its own: the heaviest carries 0.35 against a threshold of
/// 0.60, so at least two have to agree. That is deliberate — every one of them is
/// noisy in isolation, and an unnecessary deload costs a week of training.
///
/// The fifth, the lifter's own answer to how tired they are
/// (<see cref="SubjectiveFatigue"/>), carries 0.20 and not 0.25 on purpose: with the reserve signal's 0.35
/// that would reach the intermediate threshold (0.60) exactly, and the two share a cause (a bad day lowers
/// both). At 0.20 the pair stays at 0.55 and a third signal has to join. That holds for the intermediate level
/// only. The advanced threshold is 0.50, where the reserve with a confirmed answer reaches it alone, as the
/// reserve with volume (0.35 + 0.15) already did; what keeps the pair rare there is the confirmation (the answer
/// has to rise two weeks running). The simulation counts the cost: false deloads of a progressing advanced
/// lifter at MAV go from 1.4% to 3.5%. The weights now sum to 1.20, so the score is no longer bounded by 1; the
/// existing weights and thresholds were not rescaled, because every earlier measurement of them
/// (<c>docs/simulations</c>) rests on them.
///
/// For that safeguard to mean anything the signals have to be independent, which is why
/// the RIR signal is measured only over sets the lifter completed. A set taken to
/// failure short of the range would otherwise push both the RIR average and the failure
/// share, and the "two must agree" rule would be satisfied by a single event.
///
/// That held for every week except the extreme one, where it was undone by a special case:
/// a week with no completed sets at all used to read the RIR signal as 1.0 - its worst
/// value - while the failure share was already 1.0 for the same reason. 0.35 + 0.25 is
/// exactly the threshold, so "every set went to failure" triggered a deload by itself. It
/// now contributes nothing, because a week with nothing completed holds no RIR evidence,
/// and the failure share is the signal that fact belongs to.
/// </summary>
public static class FatigueEvaluator
{
    /// <summary>Score at or above which the next week is turned into a deload.</summary>
    public const decimal DeloadThreshold = 0.60m;

    // Odstupanje RIR-a se meri u odnosu na ono što je za dati cilj uopšte dostižno
    // (WeeklyFatigue.AchievableRirDeficit), a ne u odnosu na fiksne dve jedinice.
    // Fiksna skala bi hipertrofiju (ciljni RIR 1) trajno stavila u podređen položaj:
    // najgore što serija bez otkaza tamo može da prijavi je -1, pa nikada ne bi mogla
    // da iskoristi ni polovinu ovog udela.
    private const decimal RirWeight = 0.35m;

    // Polovina serija do otkaza je nedelja izvučena preko svake mere.
    private const decimal FailureShareAtFullWeight = 0.5m;
    private const decimal FailureWeight = 0.25m;

    // Pad procenjenog 1RM od 5% je jasan gubitak performansi, ne dnevna oscilacija.
    private const decimal E1RmDropAtFullWeight = 0.05m;
    private const decimal E1RmWeight = 0.25m;

    // Ispod 80% MRV-a volumen ne doprinosi; na samom MRV-u doprinosi u punoj meri.
    private const decimal VolumeShareFloor = 0.80m;
    private const decimal VolumeShareAtFullWeight = 1.00m;
    private const decimal VolumeWeight = 0.15m;

    // Lifter's own answer; 0.20 and not 0.25, see the summary above.
    private const decimal SubjectiveWeight = 0.20m;

    /// <summary>
    /// Returns the fatigue score of the week, from 0 (fresh) to 1.20 (every signal maxed; the first four
    /// reach 1.00, the lifter's own answer adds up to 0.20).
    /// </summary>
    public static decimal Score(WeeklyFatigue fatigue)
    {
        ArgumentNullException.ThrowIfNull(fatigue);

        // Nedelja bez ijedne dovršene serije nema prosek koji bi se merio, pa ovaj signal
        // doprinosi nulom. Ranije je takvo odsustvo čitano kao najgore moguće očitavanje
        // (1.0), što je istu činjenicu — "sve je išlo do otkaza" — pustilo da puni i ovaj
        // signal i udeo otkaza: 0.35 + 0.25 = tačno prag, iz jednog uzroka. Merenjem se
        // videlo i kao litica: dvadeset otkaza je davalo 0.60, a devetnaest otkaza uz JEDNU
        // dovršenu seriju na cilju 0.25.
        var rir = Normalize(-fatigue.AverageRirDeviation, 0m, Math.Max(1m, fatigue.AchievableRirDeficit));
        var failures = Normalize(fatigue.FailureShare, 0m, FailureShareAtFullWeight);
        var e1Rm = Normalize(ConfirmedStrengthDrop(fatigue), 0m, E1RmDropAtFullWeight);
        var volume = Normalize(fatigue.VolumeVsMrvShare, VolumeShareFloor, VolumeShareAtFullWeight);
        var subjective = Normalize(ConfirmedSubjectiveRise(fatigue), 0m, SubjectiveFatigue.RiseAtFullWeight);

        return rir * RirWeight
               + failures * FailureWeight
               + e1Rm * E1RmWeight
               + volume * VolumeWeight
               + subjective * SubjectiveWeight;
    }

    /// <summary>
    /// Weighted mean of (effective RIR - target RIR) over the sets the lifter completed,
    /// i.e. those not taken to failure; 0 when there are none. Failures are left out so
    /// that this signal and the failure share stay two separate measurements.
    ///
    /// Effective RIR is <see cref="WorkingSet.EffectiveRir"/>, the measure progression uses.
    /// A set stopped below the range floor with reserve left is therefore "harder than
    /// planned" here as well; read as raw RIR it scored as easier, so the same set pulled
    /// progression down and the fatigue score toward "fresh".
    ///
    /// This is the <b>only</b> definition of the signal. The volume limits used to compute
    /// their own over every set including failures, which on the same three sets read -2
    /// where this reads 0 - and there a single failed set blocked both halves of the "had
    /// reps to spare" test, which is an AND. Same name, two measures, one of them counting
    /// one event twice.
    /// </summary>
    public static decimal AverageRirDeviation(IEnumerable<RirSample> sets)
    {
        ArgumentNullException.ThrowIfNull(sets);

        var completed = sets.Where(sample => !sample.Set.IsFailure).ToList();
        var weight = completed.Sum(sample => sample.Weight);

        if (weight == 0m)
        {
            return 0m;
        }

        return completed.Sum(sample =>
            sample.Weight * (sample.Set.EffectiveRir(sample.RepRangeMin) - sample.TargetRir)) / weight;
    }

    /// <summary>
    /// The week's drop in strength as the score reads it: the drop itself, but only when the
    /// previous comparable week was a decline as well (by
    /// <see cref="VolumeAdaptation.StrengthChangeThreshold"/>; the volume limits now judge the
    /// mean of two readings against a threshold of their own); otherwise zero.
    ///
    /// The "two signals must agree" rule assumes the signals are independent, and a single
    /// strength reading is not independent of the RIR signal. One weak day lowers both: the
    /// lifter brings the same load and the same rep goal, reports less in reserve, and the
    /// week's estimate falls with it. A reading is mostly that kind of noise - a one-rep max
    /// varies between sessions by a median 4.2% (Grgic et al. 2020), more than a week of real
    /// progress - so a lifter who truly progressed 1% a week crossed the threshold on RIR and
    /// strength together, from one cause. Simulated with the noise model of the volume limits
    /// (reading sd 3.5%) and a lifter who keeps the rep goal and reports the reserve honestly,
    /// over a six-week periodized block (the score acts after weeks 2, 3 and 4): a fatigue
    /// deload in 12.5% of blocks at MAV and 53% at MRV; with the confirmation 0.3% and 3%. A
    /// real decline of 3% a week at MRV is caught in 55% of blocks rather than 98%
    /// (docs/simulations/fatigue_signal_noise.py). A lifter who instead stops at the target
    /// RIR moves the RIR signal only by misjudging it, and was rarely deloaded either way.
    ///
    /// Two consequences of the block's shape. In a four-week flat block the strength term can
    /// no longer pull a deload at all: week 2 has nothing to confirm it, and week 3's score
    /// would act on week 4, which is the planned deload already. Failures, RIR and volume still
    /// can. And the gate applies to every pair the strength term joins - failures with
    /// strength, volume with strength - not only to the RIR pair the argument was made for. At
    /// the advanced level's threshold of 0.50 the gate helps little at MRV, because RIR and
    /// volume reach 0.50 without strength.
    ///
    /// Requiring the previous reading to be a decline, rather than both readings to be large,
    /// keeps the size of this week's drop: two readings share the week between them, so noise
    /// makes them disagree in sign, while a real decline makes them agree.
    /// </summary>
    public static decimal ConfirmedStrengthDrop(WeeklyFatigue fatigue)
    {
        ArgumentNullException.ThrowIfNull(fatigue);

        var confirmed = fatigue.PreviousE1RmChangeShare <= -VolumeAdaptation.StrengthChangeThreshold;

        return confirmed ? Math.Max(0m, -fatigue.E1RmChangeShare) : 0m;
    }

    /// <summary>
    /// The week's rise in the lifter's own answer as the score reads it: the rise itself, but only when the
    /// previous week rose as well (by <see cref="SubjectiveFatigue.RiseToConfirm"/>); otherwise zero.
    ///
    /// For the same reason as the strength term: one bad day lowers the week's strength and the reserve the
    /// lifter reports, and raises the answer, so one cause would be counted three times. Two weeks in a row
    /// of feeling worse than one's own baseline is a different thing; a mood that is bad for a day is rarely
    /// bad for two weeks.
    ///
    /// Two consequences of the block's shape, both the same as the strength term's. A flat block of four
    /// weeks scores only week 2 in time to matter, and week 2 has no earlier rise to confirm it, so the answer
    /// cannot pull a deload there. And a lifter who gives no answers is scored exactly as before.
    /// </summary>
    public static decimal ConfirmedSubjectiveRise(WeeklyFatigue fatigue)
    {
        ArgumentNullException.ThrowIfNull(fatigue);

        var confirmed = fatigue.PreviousSubjectiveRise >= SubjectiveFatigue.RiseToConfirm;

        return confirmed ? Math.Max(0m, fatigue.SubjectiveRise) : 0m;
    }

    /// <summary>
    /// True when the week's fatigue justifies deloading the next one.
    /// </summary>
    public static bool ShouldDeload(WeeklyFatigue fatigue)
    {
        return Score(fatigue) >= DeloadThreshold;
    }

    /// <summary>
    /// Maps a raw signal onto 0..1, where <paramref name="floor"/> contributes nothing
    /// and <paramref name="ceiling"/> contributes fully.
    /// </summary>
    private static decimal Normalize(decimal value, decimal floor, decimal ceiling)
    {
        if (ceiling <= floor)
        {
            return 0m;
        }

        return Math.Clamp((value - floor) / (ceiling - floor), 0m, 1m);
    }
}
