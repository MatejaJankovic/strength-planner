using StrengthPlanner.Domain.Enums;

namespace StrengthPlanner.Domain.Algorithms;

/// <summary>
/// Turns the lifter's experience level into the programming decisions the handbook ties
/// to it.
///
/// The handbook devotes a whole table to the three levels, and its closing line is the
/// point: <i>"napredni vežbač bi pregoreo od treninga početnika"</i>. The same plan is
/// not merely suboptimal for a different level — it is the wrong plan.
///
/// Four things follow from the level:
///
/// <list type="bullet">
/// <item>how many exercises a session holds, and how they split between compound and
/// isolation — <i>"2-3 složene vežbe po treningu"</i> for a beginner; the handbook's
/// <i>"do 3 složene vežbe nedeljno, pretežno izolacije"</i> for an advanced lifter is not
/// followed, see <see cref="MaxCompoundsPerSession"/>;</item>
/// <item>sets per exercise — beginners run <i>"srednji volumen, ali visok intenzitet"</i>,
/// intermediates <i>"veći volumen"</i>; the handbook's <i>"manji volumen, uz napredne
/// tehnike"</i> for advanced lifters is not followed, see
/// <see cref="StartingSetsPerExercise"/>;</item>
/// <item>where the volume landmarks start, because a beginner grows on less volume and
/// has less work capacity, and an advanced lifter needs more to keep growing;</item>
/// <item>whether fatigue should pull a deload forward at all — the handbook is blunt that
/// <i>"početnici ne treba da razmišljaju o ovome"</i>.</item>
/// </list>
/// </summary>
public static class ExperienceProgramming
{
    /// <summary>
    /// Working sets per exercise the plan starts with.
    ///
    /// Never fewer for a level whose volume landmarks sit higher (<see cref="LandmarkScale"/>).
    /// The advanced lifter used to start at three - the handbook's <i>"manji volumen, uz
    /// napredne tehnike"</i> - while their landmarks were scaled by 1.2, the highest of the
    /// three levels. The two pulled in opposite directions, and balancing patched the gap: in
    /// an advanced hypertrophy week of the built-in templates of three days or more it raised
    /// 155 of 195 exercises, 131 of them to the drift limit (80 at four sets). The handbook's
    /// smaller volume assumes the advanced techniques that carry the rest of the stimulus
    /// (drop sets, rest-pause), and
    /// this application does not model them; without them, fewer sets is simply less
    /// stimulus for the lifter who needs the most (Schoenfeld et al. 2019: in trained men,
    /// more sets gave more hypertrophy). Measured over every training week of the built-in
    /// templates of three days or more, the advanced hypertrophy prescription fell below MEV
    /// in 153 of 240 muscle-weeks on the flat model at three sets, and in 75 at four.
    /// </summary>
    public static int StartingSetsPerExercise(ExperienceLevel level) => level switch
    {
        // Srednji volumen uz visok intenzitet: napredak je još linearan i dolazi
        // od učenja pokreta, ne od gomilanja serija.
        ExperienceLevel.Beginner => 3,

        // Veći volumen — ovde je volumen glavna poluga napretka.
        ExperienceLevel.Intermediate => 4,

        // Isto koliko i srednji nivo: granice su mu više (×1.2), a napredne tehnike, uz
        // koje priručnik traži manji volumen, aplikacija ne modeluje.
        ExperienceLevel.Advanced => 4,

        _ => 3
    };

    /// <summary>
    /// How many exercises a single session holds. An advanced lifter trains fewer things
    /// per session but harder; a beginner needs room for the basic patterns.
    /// </summary>
    public static int ExercisesPerSession(ExperienceLevel level) => level switch
    {
        ExperienceLevel.Beginner => 5,
        ExperienceLevel.Intermediate => 6,
        ExperienceLevel.Advanced => 6,
        _ => 6
    };

    /// <summary>
    /// Most compound exercises allowed in one session. Compounds carry the largest stimulus but also the most fatigue,
    /// so a beginner, who recovers best from them, gets one more than everybody else.
    ///
    /// The advanced lifter gets two, as many as the intermediate one, in every block. The handbook's <i>"do 3 složene
    /// vežbe nedeljno, pretežno izolacije"</i> used to be read as one per session outside a strength block, and a day
    /// then trained either half of the back but never both: Upper/Lower never rowed, and the upper back sat under MEV in
    /// every hypertrophy week of it. Measured over every hypertrophy week of the built-in templates after balancing, one
    /// compound left 292 muscle-weeks of an advanced lifter trained but below MEV and another 126 without a single set, two
    /// leave 116 and another 108, and those 108 are abs and calves alone (docs/features/advanced-two-compounds.md). In a strength block two were
    /// already the least a session held: strength is specific to the lift and grows with how often it is trained
    /// (Pelland et al. 2025; Grgic et al. 2018).
    ///
    /// "One more for every level" was measured and rejected: a third compound for the
    /// intermediate lifter put the Upper/Lower strength prescription at 22 sets of quads
    /// against an MRV of 20, and a lifter who keeps the template's sets gets exactly that.
    /// </summary>
    public static int MaxCompoundsPerSession(ExperienceLevel level) => level switch
    {
        ExperienceLevel.Beginner => 3,
        ExperienceLevel.Intermediate => 2,
        ExperienceLevel.Advanced => 2,
        _ => 2
    };

    /// <summary>
    /// Multiplier applied to the seeded MEV/MAV/MRV values.
    ///
    /// A beginner grows on less volume - untrained muscle responds to almost any stimulus -
    /// and has the least work capacity, so the whole band sits lower. An advanced lifter
    /// needs more volume to keep growing and tolerates it. Personal adaptation then moves
    /// from this starting point rather than from the population average.
    ///
    /// The reason used to be given the wrong way round: "a beginner's set is a weaker
    /// stimulus" would call for <i>more</i> sets, not fewer.
    /// </summary>
    public static decimal LandmarkScale(ExperienceLevel level) => level switch
    {
        ExperienceLevel.Beginner => 0.8m,
        ExperienceLevel.Intermediate => 1.0m,
        ExperienceLevel.Advanced => 1.2m,
        _ => 1.0m
    };

    /// <summary>
    /// Fatigue score at or above which the next week becomes a deload, or null when
    /// fatigue should not pull a deload forward at all.
    ///
    /// Beginners get null on purpose. The handbook says of deloads that <i>"Početnici ne
    /// treba da razmišljaju o ovome"</i>, and in untrained men deloads scheduled in weeks 4
    /// and 8 neither helped nor hindered hypertrophy and strength endurance (Pancar et al.
    /// 2026). The study did not test a deload triggered by fatigue, so it does not show what
    /// one would gain; it gives no reason to add one, and the handbook's position stands. A periodized block keeps its planned
    /// deload; a flat one has none (<see cref="Periodization.HasPlannedDeload"/>).
    ///
    /// The reason used to be that beginners misjudge RIR. That is the handbook's claim, but
    /// the meta-analysis on RIR accuracy found no effect of training experience on it
    /// (Halperin et al. 2022), so it is no longer given as the reason.
    /// </summary>
    public static decimal? DeloadThreshold(ExperienceLevel level) => level switch
    {
        ExperienceLevel.Beginner => null,
        ExperienceLevel.Intermediate => 0.60m,
        ExperienceLevel.Advanced => 0.50m,
        _ => 0.60m
    };

    /// <summary>
    /// Scales a seeded landmark, never below one set — except a seeded zero, which stays zero.
    /// An MEV of zero says the muscle needs no direct work because compound lifts already
    /// stimulate it (the front delt from pressing, the rear delt from rowing); no level turns
    /// that into a minimum.
    /// </summary>
    public static int ScaleLandmark(int seeded, ExperienceLevel level)
    {
        if (seeded == 0)
        {
            return 0;
        }

        var scaled = (int)Math.Round(seeded * LandmarkScale(level), MidpointRounding.AwayFromZero);

        return Math.Max(1, scaled);
    }

    /// <summary>
    /// Scales a whole landmark triple, keeping MEV &lt; MAV &lt; MRV. Rounding can collapse
    /// a narrow band, so the order is restored rather than trusted.
    /// </summary>
    public static VolumeLandmarkValues ScaleLandmarks(VolumeLandmarkValues seeded, ExperienceLevel level)
    {
        ArgumentNullException.ThrowIfNull(seeded);

        var mev = ScaleLandmark(seeded.Mev, level);
        var mrv = Math.Max(mev + VolumeAdaptation.MinBandWidth, ScaleLandmark(seeded.Mrv, level));
        var mav = Math.Clamp(ScaleLandmark(seeded.Mav, level), mev + 1, mrv - 1);

        return new VolumeLandmarkValues(mev, mav, mrv);
    }
}
