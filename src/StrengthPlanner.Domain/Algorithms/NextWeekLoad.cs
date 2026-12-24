namespace StrengthPlanner.Domain.Algorithms;

/// <summary>What a week asks of one exercise: rep range and reps in reserve.</summary>
/// <param name="RepRangeMin">Floor of the rep range.</param>
/// <param name="RepRangeMax">Top of the rep range.</param>
/// <param name="TargetRir">Reps the lifter should leave in reserve.</param>
public sealed record LoadPrescription(int RepRangeMin, int RepRangeMax, int TargetRir)
{
    /// <summary>Floor of the rep range.</summary>
    public int RepRangeMin { get; } = RequireRepetitions(RepRangeMin);

    /// <summary>
    /// The rules of load read repetitions, and an exercise done for time has none: its rep range is zero, which
    /// they would read as the heaviest range there is. A caller that forgot the case fails here instead of
    /// prescribing a load from it.
    /// </summary>
    internal static int RequireRepetitions(int repRangeMin)
    {
        if (repRangeMin < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(repRangeMin),
                repRangeMin,
                "A load can only be worked out from a rep range.");
        }

        return repRangeMin;
    }

    /// <summary>Whether another week asks for exactly the same thing.</summary>
    public bool Matches(LoadPrescription other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return RepRangeMin == other.RepRangeMin
               && RepRangeMax == other.RepRangeMax
               && TargetRir == other.TargetRir;
    }
}

/// <summary>
/// The load the same exercise gets next week.
///
/// The rules used to live inside <c>SessionService</c>, and one branch of that method
/// skipped them: an exercise with no logged sets copied its planned weight forward
/// untouched, so a deload week inherited 100% of it instead of 90%, and a periodized week
/// that prescribes a different rep range inherited a weight derived for the old one.
/// Deciding it in one place means an exercise that was skipped is treated like one that was
/// trained — just without evidence of its own.
/// </summary>
public static class NextWeekLoad
{
    /// <summary>
    /// Load for the next week, or null when nothing is known about the exercise at all.
    /// A null result leaves the stored target untouched rather than erasing it.
    /// </summary>
    /// <param name="referenceWeightKg">
    /// Heaviest load lifted this session (<see cref="WorkingLoad.ReferenceWeightKg"/>), or the
    /// planned weight when nothing was logged.
    /// </param>
    /// <param name="progressionWeightKg">
    /// What <see cref="ProgressionEngine"/> proposed, or null when there was nothing to judge.
    /// </param>
    /// <param name="current">Prescription this session was performed against.</param>
    /// <param name="next">Prescription of the week being filled in.</param>
    /// <param name="nextIsDeload">Whether that week is a deload.</param>
    /// <param name="oneRepMaxKg">Recent estimated one-rep max, or null. Always a total load.</param>
    /// <param name="weightStepKg">Smallest load increment of the exercise.</param>
    /// <param name="bodyweightLoadKg">
    /// Body mass this exercise will carry next week, or zero for external load. Every input
    /// and the result are <b>added</b> kilograms; the rules themselves work on the total.
    /// </param>
    public static decimal? For(
        decimal? referenceWeightKg,
        decimal? progressionWeightKg,
        LoadPrescription current,
        LoadPrescription next,
        bool nextIsDeload,
        decimal? oneRepMaxKg,
        decimal weightStepKg,
        decimal bodyweightLoadKg = 0m)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(next);

        var calculator = new E1RmCalculator();

        // Rasterećenje: 90% onoga što je STVARNO podignuto, bez progresije. Kad nije
        // podignuto ništa, ide 90% težine izvedene iz maksimuma za tekući propis - deload ne
        // sme da nasledi punu težinu samo zato što je vežba preskočena. (Serije se polove
        // odvojeno, u periodizaciji; ovde je reč samo o opterećenju.)
        if (nextIsDeload)
        {
            // Iz maksimuma se prvo izvodi radna težina onakva kakva bi bila propisana (na
            // mreži koraka), pa se tek ona rastereti: deload se meri prema težini koju bi
            // vežbač dobio, a ne prema nezaokruženom broju iz formule.
            var baseTotalKg = referenceWeightKg is not null
                ? referenceWeightKg.Value + bodyweightLoadKg
                : oneRepMaxKg is null
                    ? (decimal?)null
                    : BodyweightLoad.AddedTarget(
                          calculator.WorkingLoadFor(oneRepMaxKg.Value, current.RepRangeMin, current.TargetRir),
                          bodyweightLoadKg,
                          weightStepKg)
                      + bodyweightLoadKg;

            return baseTotalKg is null
                ? null
                : DeloadLoad(baseTotalKg.Value, bodyweightLoadKg, weightStepKg);
        }

        if (next.Matches(current))
        {
            return progressionWeightKg
                   ?? referenceWeightKg
                   ?? WorkingLoadOrNull(calculator, oneRepMaxKg, next, weightStepKg, bodyweightLoadKg);
        }

        // Naredna nedelja traži drugačiji propis, pa nošenje iste težine nema smisla:
        // nedelja koja pada sa 12 na 5 ponavljanja mora da bude teža. Težina se izvodi iz
        // procene maksimuma i propisa te nedelje, isto kao pri generisanju prve nedelje.
        //
        // Osim kad o vežbi više govori ono što je podignuto (vidi CarriesTheLift).
        var known = progressionWeightKg ?? referenceWeightKg;
        var fromMaximum = WorkingLoadOrNull(calculator, oneRepMaxKg, next, weightStepKg, bodyweightLoadKg);

        if (known is null
            || (fromMaximum is not null
                && !CarriesTheLift(referenceWeightKg ?? known.Value, bodyweightLoadKg, weightStepKg, current)))
        {
            return fromMaximum;
        }

        // Ono što je planirano (ili odrađeno) za tekući propis nosi svoj implicitni maksimum, pa se iz njega dobija
        // težina za novi propis. Nošenje neizmenjene težine u drugi rep-opseg je jedino što je sigurno pogrešno.
        var impliedOneRepMax = calculator.ImpliedOneRepMax(
            known.Value + bodyweightLoadKg,
            current.RepRangeMin,
            current.TargetRir);
        var carried = BodyweightLoad.AddedTarget(
            calculator.WorkingLoadFor(impliedOneRepMax, next.RepRangeMin, next.TargetRir),
            bodyweightLoadKg,
            weightStepKg);

        // Progresija je korak dala prema dnu OVE nedelje. Kad sledeća ima više dno (obrnut blok), taj korak ne mora da stane:
        // 12 kg x 10 u opsegu 6-10 zarađuje 14, a 14 kg u 8-12 je šest ponavljanja do otkaza. Procena maksimuma to zna, pa
        // tada odlučuje lakša od dve. Preko Epley granice procena je stara, i ne pita se.
        return current.RepRangeMax <= TrainingConstants.EpleyRepCap
               && next.RepRangeMin > current.RepRangeMin
               && fromMaximum < carried
            ? fromMaximum
            : carried;
    }

    /// <summary>
    /// Whether next week's load follows from the load itself rather than from the estimated maximum. Two cases:
    ///
    /// <list type="bullet">
    /// <item>A range above the Epley cap (an isolation of the lifter's own template or of an older block, 10-20). Most
    /// of its sets write no estimate, so the maximum on file comes from an earlier, lighter set: 10 kg x 20 was
    /// followed by 8 kg, from an estimate of 11.2 kg, where progression asked for 12.</item>
    /// <item>A load so light that one step does not fit the prescription. Progression hands such a step out only once
    /// the reps have earned it (<see cref="StepAbsorption"/>); a load derived from the maximum would hand it out by
    /// rounding. Measured in the review of #200: a lateral raise of 8 kg on a 2 kg step, two weeks of 12 reps, then
    /// 10 kg in the third - for four reps.</item>
    /// </list>
    /// </summary>
    public static bool CarriesTheLift(
        decimal loadKg, decimal bodyweightLoadKg, decimal weightStepKg, LoadPrescription prescription)
    {
        ArgumentNullException.ThrowIfNull(prescription);

        return prescription.RepRangeMax > TrainingConstants.EpleyRepCap
               || (!StepAbsorption.IsNarrow(prescription.RepRangeMin, prescription.RepRangeMax, prescription.TargetRir)
                   && !StepAbsorption.FitsAtTarget(
                       loadKg + bodyweightLoadKg,
                       weightStepKg,
                       prescription.RepRangeMin,
                       prescription.RepRangeMax,
                       prescription.TargetRir));
    }

    /// <summary>
    /// The added load a deload week gets from the full load it lightens: 90% of the total,
    /// rounded to the step, and lighter than the full load whenever the step allows it.
    ///
    /// The last clause is new. On a light load 90% rounds straight back onto the load it
    /// came from - 10 kg on a 2 kg step: 9 rounds to 10 - so a deload of a lateral raise was
    /// a deload in sets only, at 100% of the weight. Measured on the unchanged code for
    /// 8, 10 and 12.5 kg (on 2 and 2.5 kg steps) and 25 kg on a 5 kg step. The deload now
    /// takes the step below instead: 8 and 10 are equally far from 9, and a deload leans to
    /// the lighter side.
    ///
    /// Two loads cannot go lighter, and keep the full load: a load of a single step (a 2 kg
    /// dumbbell - the step below is nothing on the bar at all, which the workout screen
    /// rightly flags as an input error), and body mass with nothing added. Both are deloaded
    /// through sets and reserve only, as every load was before this rule.
    ///
    /// One rule for both callers - the week after this one and the auto-deload that turns a
    /// planned week into a deload - because the same 90% used to be written twice, and two
    /// copies of a rule are how round 9 lost a column in one of three mappings.
    /// </summary>
    /// <param name="fullTotalKg">
    /// The load being lightened, body portion included: what was lifted, or what the week
    /// would have prescribed.
    /// </param>
    /// <param name="bodyweightLoadKg">Body mass the exercise carries; zero for external load.</param>
    /// <param name="weightStepKg">Smallest load increment of the exercise.</param>
    public static decimal DeloadLoad(decimal fullTotalKg, decimal bodyweightLoadKg, decimal weightStepKg)
    {
        var deloadKg = BodyweightLoad.AddedTarget(
            fullTotalKg * TrainingConstants.DeloadWeightFactor,
            bodyweightLoadKg,
            weightStepKg);
        var fullKg = fullTotalKg - bodyweightLoadKg;

        // Teret lakši od koraka (1 kg na koraku od 2) se zaokružuje na nulu: spolja
        // opterećena vežba ne ostaje prazna, nego zadržava ono što je podignuto.
        if (fullKg > 0 && deloadKg <= 0 && bodyweightLoadKg <= 0)
        {
            return fullKg;
        }

        if (fullKg <= 0 || deloadKg < fullKg)
        {
            return deloadKg;
        }

        var stepBelowKg = WeightMath.StepBelow(fullKg, weightStepKg);

        // Korak ispod ne postoji (težina od jednog koraka, ili podignuto manje od koraka):
        // deload ostaje na punoj težini, a nikad iznad nje - 9 kg na koraku od 10 kg se
        // inače zaokruživalo na 10.
        return stepBelowKg > 0 ? stepBelowKg : fullKg;
    }

    /// <summary>
    /// Recovers the load a deload week was derived from: it carries 90% of what was lifted
    /// before it, so dividing that factor out restores the reference.
    ///
    /// A deload is a pause, not a step back. Progressing from its lightened sets would write
    /// a load below the one already earned into the week that follows — which exists whenever
    /// fatigue pulled the deload forward and released the planned one.
    ///
    /// Rounded <b>down</b> to the step on purpose. The deload weight was itself rounded, so
    /// the division is not an exact inverse: on a 10 kg step a deload of 50 kg (derived from
    /// 50) divides to 55.6, and rounding to the nearest step would restore 60 kg — a load
    /// the lifter never touched. Rounding down can only ever restore the same load or one
    /// step less.
    ///
    /// The factor applies to the total, so the body portion is added before dividing and
    /// taken off again after: a pull-up deloaded from a belt must restore what was on that
    /// belt, not 90% of it.
    ///
    /// Zero added kilograms is the one value that cannot be undone, and it is returned as
    /// it is. <see cref="BodyweightLoad.AddedTarget"/> clamps there, so a zero says only
    /// "the deload wanted no more than the body" — the load it was derived from is gone.
    /// Dividing anyway restores about 11% of body mass out of nothing: a lifter who does
    /// pull-ups with nothing added came back from a deload week prescribed 8 kg on a belt.
    /// Understating is the safe direction here, and it self-corrects in one session through
    /// the RIR correction, while an invented 8 kg is a week of missed sets.
    /// </summary>
    public static decimal? UndoDeload(
        decimal? deloadWeightKg,
        decimal weightStepKg,
        decimal bodyweightLoadKg = 0m)
    {
        if (deloadWeightKg is null)
        {
            return null;
        }

        if (deloadWeightKg.Value <= 0)
        {
            return 0m;
        }

        var restoredTotalKg =
            (deloadWeightKg.Value + bodyweightLoadKg) / TrainingConstants.DeloadWeightFactor;

        return Math.Max(0m, WeightMath.FloorToStep(restoredTotalKg - bodyweightLoadKg, weightStepKg));
    }

    /// <summary>
    /// How much the next load differs from what was lifted, or null when either is unknown.
    /// The summary reports this instead of "every set reached the top of the range".
    /// </summary>
    public static decimal? ChangeKg(decimal? referenceWeightKg, decimal? nextWeightKg)
    {
        if (referenceWeightKg is null || nextWeightKg is null)
        {
            return null;
        }

        return nextWeightKg.Value - referenceWeightKg.Value;
    }

    private static decimal? WorkingLoadOrNull(
        E1RmCalculator calculator,
        decimal? oneRepMaxKg,
        LoadPrescription prescription,
        decimal weightStepKg,
        decimal bodyweightLoadKg)
    {
        return oneRepMaxKg is null
            ? null
            : BodyweightLoad.AddedTarget(
                calculator.WorkingLoadFor(
                    oneRepMaxKg.Value,
                    prescription.RepRangeMin,
                    prescription.TargetRir),
                bodyweightLoadKg,
                weightStepKg);
    }
}
