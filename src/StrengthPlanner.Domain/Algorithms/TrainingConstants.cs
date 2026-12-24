namespace StrengthPlanner.Domain.Algorithms;

/// <summary>
/// Shared training algorithm constants used by progression, auto-regulation and e1RM calculations.
/// </summary>
public static class TrainingConstants
{
    // Korekcija po RIR poenu nije konstanta: izvodi se iz Epley-a za propis vežbe
    // (ProgressionEngine.CorrectionPerRirPoint). Ovo je samo njena granica.
    public const decimal MaxCorrection = 0.10m;

    /// <summary>
    /// How much lighter a load derived from a maximum is for every set after the first.
    ///
    /// The maximum speaks about one set, and the later ones start tired: with the load the first set allows, the reserve
    /// is spent before the last. The size is the owner's choice from a simulation over whole blocks, where a set was
    /// assumed to cost 1 to 3% of strength (docs/features/set-fatigue-allowance.md). One percent leaves the first set a
    /// little easier than its target instead of the last ones at failure. How much a lifter really loses depends on the
    /// exercise and the rest between sets, so this is an allowance and not a measurement; progression corrects the rest
    /// from the sets that were done.
    /// </summary>
    public const decimal SetFatigueAllowance = 0.01m;

    /// <summary>
    /// How far above a load derived from a maximum the next step may sit and still count as reached. The maximum is
    /// stored with two decimals (<see cref="OneRepMaxDecimals"/>), so a load read back from it is off by up to half a
    /// hundredth of a kilogram.
    /// </summary>
    public const decimal LoadRoundingToleranceKg = 0.01m;

    /// <summary>
    /// How many reps harder than its target reserve a session below the range floor must have
    /// been before a downward correction that rounding erased moves the load down by a whole
    /// step.
    ///
    /// On a light load the step is too coarse to express a correction: 10% of a 10 kg
    /// dumbbell is half its 2 kg step, so the load rounds back to itself and a lifter who
    /// cannot reach the range stays below it. A whole step down is a larger change than the
    /// correction asked for, so it is kept for a session that clearly missed: 5, 4 and 4 reps
    /// at RIR 1, against 8-12 with a target of RIR 1, fall 3.67 reps short and step down; one
    /// set to failure a rep under the floor falls 2 short, and the lifter builds reps at the
    /// same load instead. The rule was first tied to the 10% cap, which the old flat 3% per
    /// point reached at 3.33. Three is a third of a rep looser: the first case it adds is a
    /// set to failure two reps under the floor (6 in 8-12), which used to hold and now steps
    /// down. A session inside the range never steps down, whatever its target reserve.
    /// </summary>
    public const int StepDownRirShortfall = 3;

    // Podrazumevani korak opterećenja kada vežba nema svoj (npr. nepoznata sprava).
    // Stvarni korak po vežbi dolazi iz EquipmentWeightStep ili korisničkog override-a.
    public const decimal WeightStepKg = 2.5m;
    public const decimal DeloadWeightFactor = 0.90m;
    /// <summary>
    /// Most reps <b>performed</b> a set may have and still give an e1RM estimate.
    ///
    /// 12 covers the compound hypertrophy range (8-12); above it the Epley estimate stops
    /// being reliable. The cap is on reps done, not on effective reps (reps + reserve), and
    /// that is deliberate: <see cref="E1RmMaxRir"/> already limits how far the estimate may
    /// extrapolate past the set - at most three reps of reserve - so effective reps reach 15
    /// at most, and only for a set that was itself inside the range. Capping effective reps at
    /// 12 instead would refuse a set of 10 at RIR 3, the most ordinary hypertrophy set there
    /// is. RIR predictions are somewhat more accurate at 12 reps to failure or fewer
    /// (Halperin et al. 2022), and keeping the reserve at three or less is what keeps the
    /// extrapolation short.
    /// </summary>
    public const int EpleyRepCap = 12;

    /// <summary>
    /// Most reps an isolation may be prescribed at all: by a lifter's own template, or by a block generated while
    /// isolations carried 10-20 (#91). A built-in template prescribes 8-12, see
    /// <see cref="GoalPrescriptions.ForExercise"/>.
    ///
    /// Above <see cref="EpleyRepCap"/> no e1RM is read, and that stays true: an isolation
    /// set of fifteen is not evidence of a maximum. What the volume limits need from those
    /// sets - whether the lifter got stronger - is read at the same load instead
    /// (<see cref="StrengthChange"/>).
    /// </summary>
    public const int IsolationMaxReps = 20;

    /// <summary>
    /// Most sets one isolation carries in a workout of a strength block.
    ///
    /// The owner's choice from measured variants (docs/features/sets-and-reps-analysis.md). The wave of a linear block
    /// raised every exercise, and balancing raised the ones that alone train a muscle to six: an advanced lifter's
    /// Upper/Lower strength week reached 120 sets, 31 in one workout. The cost is that the side delts, calves and
    /// biceps of such a block sit a little under their MEV more often. They are not what the block is for.
    /// </summary>
    public const int IsolationMaxSetsInStrength = 4;

    /// <summary>
    /// Most sets one isolation carries in a workout of any other block. One more than in a strength block: in a
    /// hypertrophy block four would leave the side delts and calves under MEV in several times as many weeks, and an
    /// advanced lifter's maintenance block needs five to reach the MEV it aims at from two exercises a week.
    /// </summary>
    public const int IsolationMaxSets = 5;

    /// <summary>
    /// Most sets the deadlift carries in a workout where it is not a main lift, that is outside a strength block.
    ///
    /// No other lift costs as much for what it builds: its glutes, hamstrings and upper back are trained by the hip
    /// thrust, the leg curl and the row at a fraction of the load. Balancing does not know that, and raised it to six
    /// sets of 8-12 at one in reserve because it alone reaches four short muscles. Measured over every hypertrophy week
    /// of the built-in templates, four instead of six leaves no more muscle-weeks below MEV; three would leave some
    /// (docs/features/advanced-two-compounds.md). In a strength block it is a main lift, and balancing
    /// does not move it; at 8-12 there it is accessory work and the limit stands.
    /// </summary>
    public const int DeadliftMaxSets = 4;

    /// <summary>
    /// The divisor of the Epley formula, 1RM = w * (1 + reps / 30). Every rule that trades
    /// reps for load reads it from here, so the estimate, the working weight and the
    /// question of whether a load step fits in a rep range all use the same curve.
    /// </summary>
    public const decimal EpleyRepDivisor = 30m;

    /// <summary>
    /// Most sets one muscle group should get in one session, counted the way weekly
    /// volume is counted (a secondary muscle takes half a set).
    ///
    /// Weekly volume is the target, but it is performed one session at a time, and the
    /// return from one session flattens out: the meta-regressions of Remmert, Pelland,
    /// Robinson, Hinson and Zourdos (2025, preprint) find a positive but diminishing
    /// dose-response per session, with no detectable benefit from sets past about eleven
    /// fractional sets in one session. A set beyond that still costs recovery.
    ///
    /// The handbook's 4-8 sets per session is MAV divided over the week's sessions - where
    /// a session usually lands, not the point past which a set stops working. Enforced as a
    /// ceiling it cuts sets that still measurably help: summed over every built-in week,
    /// 8 removed 3,884.5 sets of weekly muscle volume where 11 removes 985.5.
    /// </summary>
    public const decimal MaxSetsPerMusclePerSession = 11m;

    /// <summary>
    /// Furthest from failure a set may be and still produce an e1RM estimate.
    ///
    /// Defined as <see cref="StimulativeVolume.FullCreditRir"/> on purpose: a set that does
    /// not count as full stimulative volume is not evidence of strength either. Epley
    /// assumes a set to failure, and research on RIR accuracy is consistent that the
    /// estimate degrades the further the lifter stops from it, and working sets are planned
    /// at RIR 1-2.
    /// </summary>
    public const int E1RmMaxRir = StimulativeVolume.FullCreditRir;

    /// <summary>
    /// Heaviest load a set, a test set or a typed maximum may carry, in kg.
    ///
    /// Report G11: the API accepted 9999 kg, and an estimate from such a set (up to 1.5 times the load by
    /// Epley within the 12-rep, 3-RIR limits) overflowed the numeric(6,2) column and answered 500. A
    /// thousand is far above any lift and keeps the largest estimate, with body mass added, well inside
    /// the column. The request DTOs carry the same number in their <c>[Range]</c>, which a test checks.
    /// </summary>
    public const int MaxLoadKg = 1000;

    /// <summary>
    /// Decimals a stored maximum keeps (the column is numeric(6,2)). Every comparison between an
    /// estimate and a stored record is made at this precision (<see cref="PersonalRecord"/>).
    /// </summary>
    public const int OneRepMaxDecimals = 2;

    // Prozor u kome se traži najbolji 1RM za start novog mezociklusa.
    public const int OneRepMaxLookbackDays = 56;

    /// <summary>
    /// How far the best estimate in the window may stand above the next best before it is
    /// treated as a single outlier rather than as progress.
    ///
    /// Five percent is chosen below the worst inflation the RIR filter still allows: a set
    /// at RIR 3 reads 150 where the same set to failure reads 140, i.e. about 7%.
    /// </summary>
    public const decimal OneRepMaxOutlierTolerance = 0.05m;

    /// <summary>
    /// How many values the window must hold before the best one may be treated as an outlier.
    ///
    /// With two values there is nothing to corroborate: "best stands more than 5% above the
    /// next" then simply means "take the lower of the two", which is the weak-day problem
    /// that picking the best was there to avoid. A lifter's first two sessions of an
    /// exercise are exactly that window.
    /// </summary>
    public const int OneRepMaxOutlierMinSamples = 3;

    // --- granice ličnog šablona ---
    //
    // Donje granice za serije i ponavljanja NISU ovde: njih već drži Periodization
    // (MinSets, MinReps, MaxReps), pa se odatle i čitaju. Da su prepisane, korisnik bi
    // mogao da unese vrednost koju bi mu propis nedelje tiho pomerio.

    /// <summary>Nedelja ima sedam dana, pa toliko ima i najviše treninga u njoj.</summary>
    public const int MaxTemplateDays = 7;

    /// <summary>
    /// Najviše vežbi u jednom danu. Šest je pun trening i za naprednog vežbača; dvanaest
    /// ostavlja prostora onome ko hoće više, a zaustavlja spisak od sto vežbi.
    /// </summary>
    public const int MaxTemplateExercisesPerDay = 12;

    /// <summary>Najviše serija po vežbi koje šablon sme da propiše.</summary>
    public const int MaxTemplateSets = 10;

    /// <summary>
    /// Seconds an exercise done for time is prescribed when the lifter's template does not say otherwise. An
    /// estimate, not a measurement: neither the handbook nor a study gives a range for holds, and these are the
    /// numbers a plank is usually written with.
    /// </summary>
    public const int HoldSecondsMin = 30;

    /// <inheritdoc cref="HoldSecondsMin"/>
    public const int HoldSecondsMax = 60;

    /// <summary>The shortest hold a template may prescribe.</summary>
    public const int MinHoldSeconds = 5;

    /// <summary>The longest hold that can be prescribed or logged: ten minutes, past any set of a workout.</summary>
    public const int MaxHoldSeconds = 600;

    /// <summary>Koliko ličnih šablona jedan nalog sme da drži.</summary>
    public const int MaxTemplatesPerUser = 20;

    /// <summary>
    /// Najveća dužina naziva dana u šablonu.
    ///
    /// Vrednost mora da važi na tri mesta odjednom: u proveri zahteva, u koloni dana
    /// šablona, i u koloni <c>WorkoutSession.DayLabel</c> — jer generator naziv dana
    /// prepisuje u oznaku treninga.
    ///
    /// Bile su dva različita broja: zahtev i šablon su dopuštali 64 znaka, a oznaka
    /// treninga je bila 32. Naziv od 33 do 64 znaka se uredno sačuva kao šablon, a plan
    /// napravljen od njega padne sa 500 na upisu — dakle greška se prijavi na ekranu koji
    /// nema veze sa mestom gde je nastala. Prijavljeno iz stvarne upotrebe.
    /// </summary>
    public const int MaxDayNameLength = 64;

    /// <summary>
    /// The longest a workout may take, from its first set to its last, and still be reported as its duration. Five
    /// hours is past any real workout: a longer span is one left open and finished another day.
    /// </summary>
    public const int MaxWorkoutMinutes = 300;

    /// <summary>
    /// The oldest a set sent late may claim to be. A set waits on the phone while there is no connection; a month
    /// covers a phone left alone for weeks, and bounds how far back a request can place a set.
    /// </summary>
    public static readonly TimeSpan MaxLoggedSetAge = TimeSpan.FromDays(30);
}
