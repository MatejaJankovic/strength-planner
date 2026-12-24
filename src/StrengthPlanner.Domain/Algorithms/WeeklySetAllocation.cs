namespace StrengthPlanner.Domain.Algorithms;

/// <summary>How much one exercise loads one muscle group: 1.0 primary, 0.5 secondary.</summary>
/// <param name="MuscleGroupId">The muscle group the exercise loads.</param>
/// <param name="Contribution">Share of a set that counts toward that muscle's weekly volume.</param>
public sealed record MuscleLoad(Guid MuscleGroupId, decimal Contribution);

/// <summary>
/// One planned exercise whose set count the allocator is allowed to move.
/// </summary>
/// <param name="Id">Opaque identity of the plan; the allocator only hands it back.</param>
/// <param name="SessionId">
/// The workout the plan belongs to. Weekly volume is the target, but it is performed one
/// session at a time, and how much of it lands in one session is a limit of its own.
/// </param>
/// <param name="PrescribedSets">
/// What experience level and periodization prescribe for this exercise this week. It is
/// the anchor the result may drift around, never a value the allocator recomputes.
/// </param>
/// <param name="Muscles">Muscle groups this exercise loads, with their contributions.</param>
/// <param name="IsMainLift">
/// A lift that carries the block's own prescription - in a strength block, a compound whose
/// base range is the strength range (<see cref="GoalPrescriptions.IsMainLift"/>). The weekly
/// volume target never moves it: its sets are the block's work, and a hypertrophy landmark
/// must not reshape them. A recovery ceiling still can, once the accessory work in reach has
/// nothing left to give. Measured before this flag, balancing a strength week cut a compound
/// below its prescription while an isolation for the same muscle in the same session could
/// still have given a set 373 times over the built-in weeks - an advanced lifter's bench
/// press at 2 sets on a Push day whose dumbbell flyes kept 5, because one bench set relieves
/// chest and triceps at once.
/// </param>
/// <param name="MaxSets">
/// Most sets this exercise may be raised to (<see cref="GoalPrescriptions.MaxSetsPerWorkout"/>), as its block was
/// generated with, or null for <see cref="WeeklySetAllocation.MaxSetsPerExercise"/>. A prescription above it stands:
/// balancing only stops adding.
/// </param>
public sealed record ExerciseSetSlot(
    Guid Id,
    Guid SessionId,
    int PrescribedSets,
    IReadOnlyList<MuscleLoad> Muscles,
    bool IsMainLift = false,
    int? MaxSets = null);

/// <summary>Where one muscle group's week should land, and where it must not go.</summary>
/// <param name="MuscleGroupId">The muscle group these limits belong to.</param>
/// <param name="TargetSets">MAV — the weekly volume actually worth aiming for.</param>
/// <param name="CeilingSets">MRV — above this the week outruns recovery.</param>
public sealed record MuscleVolumeTarget(Guid MuscleGroupId, decimal TargetSets, decimal CeilingSets);

/// <summary>
/// Chooses how many sets each exercise of a week gets, so that the week as a whole lands
/// in the optimal volume zone of every muscle it trains.
///
/// Until now the set count came from the experience level alone (then three, four, three) and
/// periodization shifted it by one — the same number for every exercise, whatever it
/// trained and however often the week trained it. Weekly volume per muscle was therefore
/// whatever the template happened to add up to. The system already knew where that volume
/// <i>should</i> land: MAV is defined as <i>"optimalan volumen treninga pri kojem se telo
/// adekvatno oporavlja i stimuliše hipertrofiju"</i>, it is stored per muscle, and it is
/// learned from the lifter's own weeks. It simply never reached the plan.
///
/// This closes that loop. The prescription stays the anchor — the handbook's level rules
/// are not overridden, only nudged by at most <see cref="MaxDriftFromPrescription"/> sets —
/// and within that window the sets are moved to whichever exercises bring their muscles
/// closest to MAV.
///
/// Two properties fall out of measuring the cost per muscle rather than per exercise, and
/// both are the behaviour a coach would want:
///
/// <list type="bullet">
/// <item>Volume is added where it is cheapest. Raising chest by one set costs one set of
/// flyes but two of bench press (which drags shoulders and triceps up with it), so
/// isolation work absorbs the corrections and the compounds are left alone.</item>
/// <item>A muscle that cannot be reached is approached, not chased. A two-day full-body
/// week has nowhere near enough room for most muscles, and the allocator gets as close as
/// the window allows instead of failing or inflating one exercise.</item>
/// <item>A correction is spread over the exercises that can take it rather than emptied
/// into the first ones the search happens to reach — see <see cref="DriftPenalty"/>.</item>
/// <item>No session carries more of one muscle than
/// <see cref="TrainingConstants.MaxSetsPerMusclePerSession"/>. The week is the target, but
/// it is performed one session at a time: before this bound the Push day of Push/Pull/Legs
/// carried 16 to 18 sets of chest, because the week trains chest nowhere else. Where
/// another session trains the muscle the excess moves there, as far as that session's own
/// window lets it take more; what does not fit is cut,
/// and the week stays below its target rather than spend recovery on sets whose return
/// can no longer be measured.</item>
/// </list>
/// </summary>
public static class WeeklySetAllocation
{
    /// <summary>
    /// Furthest the weekly volume target may pull an exercise away from its prescription.
    ///
    /// The prescription encodes the handbook's rule that the level, not the arithmetic,
    /// decides the shape of a session — <i>"napredni vežbač bi pregoreo od treninga
    /// početnika"</i>. Left unbounded, one large muscle group short of its MAV would pile
    /// sets onto a beginner's session until it stopped being a beginner's session.
    /// </summary>
    public const int MaxDriftFromPrescription = 2;

    /// <summary>Below this an exercise stops being trained, same bound periodization uses.</summary>
    public const int MinSetsPerExercise = Periodization.MinSets;

    /// <summary>
    /// Most sets one exercise carries in one session. Past roughly this point the sets
    /// stop adding stimulus and only add fatigue — the extra volume belongs on another
    /// exercise, or another day.
    /// </summary>
    public const int MaxSetsPerExercise = 6;

    /// <summary>
    /// How much heavier a set past a ceiling weighs than a set short of MAV. Both ceilings
    /// are priced the same: MRV for the week, and
    /// <see cref="TrainingConstants.MaxSetsPerMusclePerSession"/> for one session.
    ///
    /// Missing the target costs progress; outrunning recovery costs the following weeks.
    /// The allocator will therefore leave a muscle well under its MAV rather than push any
    /// muscle over its MRV to get there.
    /// </summary>
    public const decimal CeilingPenalty = 4m;

    /// <summary>
    /// Small cost for standing away from the prescription, growing with the square of the
    /// distance.
    ///
    /// Without it the search cannot tell four exercises at four sets from two at six and
    /// two left at two — both land the week on the same total, so it takes whichever it
    /// reaches first, which is always the earliest exercises of the earliest day. Those are
    /// not the same week: the second dumps the entire correction on Monday and leaves
    /// Thursday short. Charging more for each further set spreads the correction across the
    /// exercises that can absorb it.
    ///
    /// It is deliberately too small to outvote the volume target. The most it can charge
    /// for one step is 0.3 (moving from one set of drift to two, the widest allowed), while
    /// the smallest improvement any move can make is 0.5 — half a set, the contribution of
    /// a secondary muscle.
    /// </summary>
    public const decimal DriftPenalty = 0.1m;

    // Zaštita, a ne granica pretrage: svaki korak strogo smanjuje cenu nad konačnim
    // skupom stanja, pa se petlja i sama zaustavlja. Ostaje da izmena funkcije cene
    // sutra ne bi mogla da je pretvori u beskonačnu.
    private const int MaxSteps = 1_000;

    private static readonly IReadOnlyDictionary<Guid, decimal> NoVolume = new Dictionary<Guid, decimal>();

    /// <summary>
    /// Sets per exercise for a week nothing has been logged in yet.
    /// </summary>
    public static IReadOnlyDictionary<Guid, int> Allocate(
        IReadOnlyList<ExerciseSetSlot> slots,
        IReadOnlyList<MuscleVolumeTarget> targets)
    {
        return Allocate(slots, targets, NoVolume, NoVolume);
    }

    /// <summary>
    /// Sets per exercise for the part of the week still to come.
    ///
    /// This is the same call for both jobs the feature does, which is why a mid-week
    /// correction cannot drift: the result is a function of the prescription and of what
    /// the week has actually banked, never of the previous answer. Re-running it after
    /// every session converges rather than compounding.
    ///
    /// The two completed measures are deliberately different, exactly as elsewhere in the
    /// system: what is still <i>missing</i> is measured in stimulative sets (a set stopped
    /// five reps short did not earn its place in the volume count), while the MRV ceiling
    /// is measured in raw sets, because recovery is spent by every set performed. Without
    /// the second measure a week of easy sets would read as a week of rest and the
    /// allocator would keep piling more on top of it.
    /// </summary>
    /// <param name="slots">Plans still open to change, in the order ties should be broken.</param>
    /// <param name="targets">MAV and MRV per muscle group the week touches.</param>
    /// <param name="completedStimulativeSets">Stimulative volume already banked this week.</param>
    /// <param name="completedRawSets">Every set already performed this week, however easy.</param>
    public static IReadOnlyDictionary<Guid, int> Allocate(
        IReadOnlyList<ExerciseSetSlot> slots,
        IReadOnlyList<MuscleVolumeTarget> targets,
        IReadOnlyDictionary<Guid, decimal> completedStimulativeSets,
        IReadOnlyDictionary<Guid, decimal> completedRawSets)
    {
        return Allocate(slots, targets, completedStimulativeSets, completedRawSets, applySessionCeiling: true);
    }

    /// <summary>
    /// The same allocation with the per-session ceiling lifted.
    ///
    /// Not a plan anyone gets: it is the answer to "did the ceiling cause this cut". An
    /// exercise the ceiling lowered holds more sets here; one that a weekly limit lowered
    /// holds the same. Reading that off a counterfactual of one exercise alone is not
    /// enough - when balancing swaps two exercises of the same muscle inside one session,
    /// putting either one back pushes the session over the ceiling, although the ceiling
    /// never asked for the swap.
    /// </summary>
    public static IReadOnlyDictionary<Guid, int> AllocateWithoutSessionCeiling(
        IReadOnlyList<ExerciseSetSlot> slots,
        IReadOnlyList<MuscleVolumeTarget> targets,
        IReadOnlyDictionary<Guid, decimal> completedStimulativeSets,
        IReadOnlyDictionary<Guid, decimal> completedRawSets)
    {
        return Allocate(slots, targets, completedStimulativeSets, completedRawSets, applySessionCeiling: false);
    }

    private static IReadOnlyDictionary<Guid, int> Allocate(
        IReadOnlyList<ExerciseSetSlot> slots,
        IReadOnlyList<MuscleVolumeTarget> targets,
        IReadOnlyDictionary<Guid, decimal> completedStimulativeSets,
        IReadOnlyDictionary<Guid, decimal> completedRawSets,
        bool applySessionCeiling)
    {
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(completedStimulativeSets);
        ArgumentNullException.ThrowIfNull(completedRawSets);

        var sets = slots.ToDictionary(slot => slot.Id, slot => slot.PrescribedSets);

        if (slots.Count == 0 || targets.Count == 0)
        {
            return sets;
        }

        var targetByMuscleGroupId = targets.ToDictionary(target => target.MuscleGroupId);
        var bounds = slots.ToDictionary(slot => slot.Id, BoundsFor);

        // Planirana serija se broji kao puna: propisana je na ciljnom RIR-u, pa je
        // pretpostavka da će i biti odrađena tako. Odrađeni deo nedelje ulazi merom
        // koja mu pripada — otuda dve projekcije nad istim planom.
        var stimulative = Project(slots, sets, completedStimulativeSets);
        var raw = Project(slots, sets, completedRawSets);
        var perSession = ProjectPerSession(slots, sets);

        // Obrnutim redom: šablon navodi glavno dizanje dana prvo, pa kad granica mora da seče,
        // a dva glavna dizanja su podjednako dobar izbor, seče se kasnije. Uživo je početnikov
        // Push dan inače završavao sa bench-om na 2 serije i incline-om na 3.
        var mainLifts = slots.Where(slot => slot.IsMainLift).Reverse().ToList();

        // Dva prolaza se smenjuju dok nijedan ništa ne pomera:
        //  - pomoćni rad slaže nedelju, a glavna dizanja stoje tamo gde su sada (na početku
        //    na propisu);
        //  - glavno dizanje sme niže samo koliko granica oporavka i dalje traži - MRV nedelje
        //    ili granica treninga - i vraća se ka propisu čim mu mesto dozvoli. Nedeljni cilj
        //    se tu ne pita, pa ga nikad ne pomera.
        // Ponavljanje nije ukras: kad drugi prolaz spusti glavno dizanje za celu seriju, u
        // treningu često ostane mesta koje je prvi prolaz već oduzeo pomoćnom radu. Bez
        // ponavljanja to mesto ostaje prazno - u 12 od 351 ugrađene nedelje bloka snage jedan
        // potez pomoćnog rada spustio bi cenu, a niko ga nije napravio.
        for (var round = 0; round < MaxSteps; round++)
        {
            var accessoriesMoved = Search(
                slots,
                slot => slot.IsMainLift ? (sets[slot.Id], sets[slot.Id]) : bounds[slot.Id],
                ceilingsOnly: false);

            var mainLiftsMoved = Search(
                mainLifts,
                slot => (bounds[slot.Id].Lower, slot.PrescribedSets),
                ceilingsOnly: true);

            if (!accessoriesMoved && !mainLiftsMoved)
            {
                break;
            }
        }

        return sets;

        bool Search(
            IReadOnlyList<ExerciseSetSlot> movable,
            Func<ExerciseSetSlot, (int Lower, int Upper)> windowFor,
            bool ceilingsOnly)
        {
            var moved = false;

            for (var step = 0; step < MaxSteps; step++)
            {
                ExerciseSetSlot? bestSlot = null;
                var bestDirection = 0;
                var bestDelta = 0m;

                // Redosled je redosled koji je pozivalac dao (dan, pa mesto u treningu), pa
                // dva jednako dobra poteza uvek završe istim izborom.
                foreach (var slot in movable)
                {
                    var (lower, upper) = windowFor(slot);
                    var current = sets[slot.Id];

                    foreach (var direction in new[] { 1, -1 })
                    {
                        var candidate = current + direction;
                        if (candidate < lower || candidate > upper)
                        {
                            continue;
                        }

                        var delta = CostDelta(
                            slot,
                            current,
                            direction,
                            stimulative,
                            raw,
                            applySessionCeiling ? perSession : null,
                            targetByMuscleGroupId,
                            ceilingsOnly);
                        if (delta < bestDelta)
                        {
                            bestDelta = delta;
                            bestSlot = slot;
                            bestDirection = direction;
                        }
                    }
                }

                if (bestSlot is null)
                {
                    return moved;
                }

                moved = true;
                sets[bestSlot.Id] += bestDirection;

                foreach (var muscle in bestSlot.Muscles)
                {
                    var change = muscle.Contribution * bestDirection;
                    stimulative[muscle.MuscleGroupId] = stimulative.GetValueOrDefault(muscle.MuscleGroupId) + change;
                    raw[muscle.MuscleGroupId] = raw.GetValueOrDefault(muscle.MuscleGroupId) + change;

                    var sessionKey = (bestSlot.SessionId, muscle.MuscleGroupId);
                    perSession[sessionKey] = perSession.GetValueOrDefault(sessionKey) + change;
                }
            }

            return moved;
        }
    }

    /// <summary>
    /// Weekly volume per muscle group that a set of choices adds up to, on top of whatever
    /// the week has already banked.
    /// </summary>
    public static Dictionary<Guid, decimal> Project(
        IReadOnlyList<ExerciseSetSlot> slots,
        IReadOnlyDictionary<Guid, int> setsBySlotId,
        IReadOnlyDictionary<Guid, decimal> completedSets)
    {
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(setsBySlotId);
        ArgumentNullException.ThrowIfNull(completedSets);

        var projected = new Dictionary<Guid, decimal>(completedSets);

        foreach (var slot in slots)
        {
            if (!setsBySlotId.TryGetValue(slot.Id, out var planned))
            {
                continue;
            }

            foreach (var muscle in slot.Muscles)
            {
                projected[muscle.MuscleGroupId] =
                    projected.GetValueOrDefault(muscle.MuscleGroupId) + (muscle.Contribution * planned);
            }
        }

        return projected;
    }

    /// <summary>
    /// Planned volume per muscle group inside each session. Only what is still planned: a
    /// session that has been logged into is not a slot, so its sets never reach here.
    /// </summary>
    public static Dictionary<(Guid SessionId, Guid MuscleGroupId), decimal> ProjectPerSession(
        IReadOnlyList<ExerciseSetSlot> slots,
        IReadOnlyDictionary<Guid, int> setsBySlotId)
    {
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(setsBySlotId);

        var projected = new Dictionary<(Guid SessionId, Guid MuscleGroupId), decimal>();

        foreach (var slot in slots)
        {
            if (!setsBySlotId.TryGetValue(slot.Id, out var planned))
            {
                continue;
            }

            foreach (var muscle in slot.Muscles)
            {
                var key = (slot.SessionId, muscle.MuscleGroupId);
                projected[key] = projected.GetValueOrDefault(key) + (muscle.Contribution * planned);
            }
        }

        return projected;
    }

    /// <summary>
    /// The window one exercise may move inside.
    ///
    /// The prescription is always inside its own window, even when it already sits outside
    /// the absolute bounds — a deload's single set is not raised to two just because the
    /// allocator would not otherwise write one. Balancing volume may refuse to help; it
    /// may not overrule a decision taken elsewhere.
    /// </summary>
    private static (int Lower, int Upper) BoundsFor(ExerciseSetSlot slot)
    {
        var lower = Math.Min(
            slot.PrescribedSets,
            Math.Max(MinSetsPerExercise, slot.PrescribedSets - MaxDriftFromPrescription));
        var upper = Math.Max(
            slot.PrescribedSets,
            Math.Min(
                Math.Min(MaxSetsPerExercise, slot.MaxSets ?? MaxSetsPerExercise),
                slot.PrescribedSets + MaxDriftFromPrescription));

        return (lower, upper);
    }

    /// <summary>
    /// How much moving one exercise by one set changes the cost of the whole week. Only
    /// the muscles that exercise loads can change, so the rest of the week is not re-summed.
    /// </summary>
    private static decimal CostDelta(
        ExerciseSetSlot slot,
        int currentSets,
        int direction,
        IReadOnlyDictionary<Guid, decimal> stimulative,
        IReadOnlyDictionary<Guid, decimal> raw,
        IReadOnlyDictionary<(Guid SessionId, Guid MuscleGroupId), decimal>? perSession,
        IReadOnlyDictionary<Guid, MuscleVolumeTarget> targetByMuscleGroupId,
        bool ceilingsOnly)
    {
        var driftBefore = currentSets - slot.PrescribedSets;
        var driftAfter = driftBefore + direction;
        var delta = DriftPenalty * ((driftAfter * driftAfter) - (driftBefore * driftBefore));

        foreach (var muscle in slot.Muscles)
        {
            if (!targetByMuscleGroupId.TryGetValue(muscle.MuscleGroupId, out var target))
            {
                continue;
            }

            var moved = muscle.Contribution * direction;

            // Glavno dizanje u drugom prolazu ne pita nedeljni cilj - samo granice oporavka.
            if (!ceilingsOnly)
            {
                var currentStimulative = stimulative.GetValueOrDefault(muscle.MuscleGroupId);
                delta += Math.Abs(currentStimulative + moved - target.TargetSets)
                         - Math.Abs(currentStimulative - target.TargetSets);
            }

            var currentRaw = raw.GetValueOrDefault(muscle.MuscleGroupId);
            delta += CeilingPenalty
                     * (Math.Max(0m, currentRaw + moved - target.CeilingSets)
                        - Math.Max(0m, currentRaw - target.CeilingSets));

            // Isto pravilo za jedan trening: serija preko granice troši oporavak, a rast od
            // nje više nije merljiv. Planirane serije ovog treninga, ne cele nedelje.
            if (perSession is not null)
            {
                var currentSession = perSession.GetValueOrDefault((slot.SessionId, muscle.MuscleGroupId));
                delta += CeilingPenalty
                         * (Math.Max(0m, currentSession + moved - TrainingConstants.MaxSetsPerMusclePerSession)
                            - Math.Max(0m, currentSession - TrainingConstants.MaxSetsPerMusclePerSession));
            }
        }

        return delta;
    }
}
