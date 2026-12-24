namespace StrengthPlanner.Domain.Algorithms;

/// <summary>What a week asks of one exercise: rep range, reps in reserve and sets.</summary>
/// <param name="RepRangeMin">Floor of the rep range.</param>
/// <param name="RepRangeMax">Top of the rep range.</param>
/// <param name="TargetRir">Reps the lifter should leave in reserve.</param>
/// <param name="Sets">
/// Sets the week prescribes, before volume balancing: the proposal changes with every finished workout, and the load should
/// not follow it.
/// </param>
public sealed record LoadPrescription(int RepRangeMin, int RepRangeMax, int TargetRir, int Sets)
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

    /// <summary>
    /// The total load, not rounded, that a maximum allows for all the sets of this prescription: what one set at the floor
    /// of the range and the target reserve could carry, less <see cref="TrainingConstants.SetFatigueAllowance"/> for each
    /// further set.
    /// </summary>
    public decimal WorkingLoad(E1RmCalculator calculator, decimal oneRepMaxKg)
    {
        ArgumentNullException.ThrowIfNull(calculator);

        return calculator.WorkingLoadFor(oneRepMaxKg, RepRangeMin, TargetRir)
               * (1 - TrainingConstants.SetFatigueAllowance * (Math.Max(1, Sets) - 1));
    }

    /// <summary>
    /// Whether another week asks for the same reps and effort, so its load carries over. A set more or less does not
    /// change that: what was lifted says more than an allowance for it.
    /// </summary>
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
    /// What a null does to a target already stored is the caller's decision.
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
                    : BodyweightLoad.AddedTargetWithin(
                          current.WorkingLoad(calculator, oneRepMaxKg.Value),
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
        // Osim kad opseg ide preko Epley granice (izolacija ličnog šablona ili starijeg bloka, 10-20): serije tamo većinom
        // ne upisuju procenu, pa maksimum na zapisu potiče iz neke ranije, lakše serije do 12. Izmereno u review-u: 10 kg
        // x 20 u linearnom bloku, pa sledeće nedelje 8 kg - iz procene od 11.2 kg, a progresija je tražila 12. Tada govori
        // sama težina treninga.
        var known = progressionWeightKg ?? referenceWeightKg;
        var fromMaximum = WorkingLoadOrNull(calculator, oneRepMaxKg, next, weightStepKg, bodyweightLoadKg);

        if (known is null)
        {
            return fromMaximum;
        }

        if (fromMaximum is not null && current.RepRangeMax <= TrainingConstants.EpleyRepCap)
        {
            return Math.Max(
                fromMaximum.Value,
                StandingLoad(
                    calculator,
                    referenceWeightKg,
                    progressionWeightKg,
                    current,
                    next,
                    oneRepMaxKg!.Value,
                    bodyweightLoadKg));
        }

        // Ono što je planirano (ili odrađeno) za tekući propis nosi svoj implicitni maksimum, pa se iz njega dobija
        // težina za novi propis. Nošenje neizmenjene težine u drugi rep-opseg je jedino što je sigurno pogrešno.
        var impliedOneRepMax = calculator.ImpliedOneRepMax(
            known.Value + bodyweightLoadKg,
            current.RepRangeMin,
            current.TargetRir);

        return BodyweightLoad.AddedTarget(
            calculator.WorkingLoadFor(impliedOneRepMax, next.RepRangeMin, next.TargetRir),
            bodyweightLoadKg,
            weightStepKg);
    }

    /// <summary>
    /// The load that stands although rounding the maximum down gives less, or zero when none does:
    ///
    /// <list type="bullet">
    /// <item>What was lifted, where the maximum allows it for one set of the next prescription and the session was not
    /// harder than planned. Rounding down and the allowance for the later sets would otherwise take it back after a
    /// session done as asked: 32.5 kg on a machine that moves by 5, or 75 kg x 8 at two in reserve in every set, which
    /// already shows how the later sets went.</item>
    /// <item>A step that progression just gave, while the next week asks for no more reps and no larger reserve. In a wide
    /// range the step is given only when the floor stays within reach (<see cref="StepAbsorption"/>). In an inverse block
    /// the floor rises: 12 kg x 10 in 6-10 earns 14, and 14 kg is six reps to failure in 8-12. A narrow range (5 x 5,
    /// 3-4) carries its step on the reserve instead, which says nothing about another prescription.</item>
    /// <item>A planned load nobody lifted, on the same condition and if the maximum still allows its floor. Progression
    /// gave it, but a maximum typed since then may have taken it back.</item>
    /// </list>
    /// </summary>
    private static decimal StandingLoad(
        E1RmCalculator calculator,
        decimal? referenceWeightKg,
        decimal? progressionWeightKg,
        LoadPrescription current,
        LoadPrescription next,
        decimal oneRepMaxKg,
        decimal bodyweightLoadKg)
    {
        var standing = 0m;

        if (referenceWeightKg is { } reference
            && !(progressionWeightKg < reference)
            && reference + bodyweightLoadKg
            <= calculator.WorkingLoadFor(oneRepMaxKg, next.RepRangeMin, next.TargetRir) + TrainingConstants.LoadRoundingToleranceKg)
        {
            standing = reference;
        }

        if (next.RepRangeMin > current.RepRangeMin
            || next.RepRangeMin + next.TargetRir > current.RepRangeMin + current.TargetRir)
        {
            return standing;
        }

        var earned = progressionWeightKg is null
            ? AllowsTheFloor(referenceWeightKg) ? referenceWeightKg : null
            : progressionWeightKg > referenceWeightKg
              && !StepAbsorption.IsNarrow(current.RepRangeMin, current.RepRangeMax, current.TargetRir)
                ? progressionWeightKg
                : null;

        return Math.Max(standing, earned ?? 0m);

        bool AllowsTheFloor(decimal? loadKg) => loadKg is not null
            && calculator.ImpliedOneRepMax(loadKg.Value + bodyweightLoadKg, next.RepRangeMin)
            <= oneRepMaxKg + TrainingConstants.LoadRoundingToleranceKg;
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
            : BodyweightLoad.AddedTargetWithin(
                prescription.WorkingLoad(calculator, oneRepMaxKg.Value),
                bodyweightLoadKg,
                weightStepKg);
    }
}
