namespace StrengthPlanner.Domain.Algorithms;

/// <summary>
/// The reps to aim at in each set today, from the same exercise last time at the same load.
///
/// Double progression moves in reps before it moves in load: at the same weight the next session
/// asks for a little more than the last one, and once every set reaches the rep target the load
/// steps (that is <see cref="ProgressionEngine"/>'s decision, not this one's). The test report asked
/// for the number to beat on the card ("Prošli put: 77,5 kg × 10, 9, 8, 8"), and for a target per set
/// derived from it ("danas 10, 9, 9, 8").
///
/// <list type="bullet">
/// <item><b>Capacity, not raw reps.</b> A set is read at today's target reserve: reps plus the reserve
/// that was really left, minus the target. 7 reps at RIR 3 against a target of 2 is a set of 8 at
/// target; a set to failure is its reps minus the target. That is how <see cref="WorkingSet.EffectiveRir"/>
/// reads a set for progression, and asking for raw reps + 1 after a failure asked for more at the
/// same load than the set showed was there (review of #182).</item>
/// <item><b>One rep more per session, in the weakest set</b>, the earliest of equal ones. Four sets of
/// +1 is a 10% jump in volume at the same load, which a lifter at the end of a range rarely has, and a
/// target that is missed every week stops being read. The weakest set is where the rep is most
/// available; the earliest of equal ones is the fresher.</item>
/// <item><b>Inside the range.</b> No set is asked for fewer reps than the floor: doing exactly a target
/// below the floor lowers the load (7, 7, 7 at target became "8, 7, 7", and 8, 7, 7 at RIR 2 steps
/// 100 kg down to 97.5), and the card warns about it (review of #182). When the floor already raises a
/// set above what it showed, that is the session's step up, and no rep is added on top. No set is asked for more than
/// the ceiling, the card's own rep target at that load
/// (<see cref="StepAbsorption.RepsToEarnStep(decimal, decimal, decimal, int, int, int)"/>): above it the
/// next thing to earn is load.</item>
/// </list>
/// </summary>
public static class SetRepTargets
{
    /// <summary>
    /// Targets for <paramref name="setCount"/> sets today, from <paramref name="lastSets"/> (in set
    /// order) at the same load. Today's extra sets repeat the last set; sets today does not have are
    /// dropped. Null when there is nothing to build from.
    /// </summary>
    /// <param name="lastSets">The sets last time, in order.</param>
    /// <param name="setCount">Sets prescribed today.</param>
    /// <param name="repRangeMin">Today's range floor; no target is lower.</param>
    /// <param name="targetRir">Today's target reserve; last time's sets are read at it.</param>
    /// <param name="ceiling">The rep target at that load; no target is higher.</param>
    public static IReadOnlyList<int>? ForSameLoad(
        IReadOnlyList<WorkingSet> lastSets,
        int setCount,
        int repRangeMin,
        int targetRir,
        int ceiling)
    {
        if (lastSets.Count == 0 || setCount <= 0 || ceiling <= 0)
        {
            return null;
        }

        var floor = Math.Clamp(repRangeMin, 1, ceiling);
        var targets = new int[setCount];
        var raisedToTheFloor = false;
        for (var index = 0; index < setCount; index++)
        {
            var set = index < lastSets.Count ? lastSets[index] : lastSets[^1];
            var capacity = CapacityAtTarget(set, repRangeMin, targetRir);
            raisedToTheFloor |= capacity < floor;
            targets[index] = Math.Clamp(capacity, floor, ceiling);
        }

        // Reaching the floor is already more than last time showed, and at target it holds the load:
        // a rep on top of it asks for more with nothing gained (6, 6, 6 became 9, 8, 8; check of #182).
        if (raisedToTheFloor)
        {
            return targets;
        }

        var weakest = -1;
        for (var index = 0; index < setCount; index++)
        {
            if (targets[index] < ceiling && (weakest < 0 || targets[index] < targets[weakest]))
            {
                weakest = index;
            }
        }

        if (weakest >= 0)
        {
            targets[weakest] += 1;
        }

        return targets;
    }

    /// <summary>
    /// The reps a set was worth at <paramref name="targetRir"/> in reserve: reps plus the reserve that
    /// was really left (none when the numbers describe failure, see <see cref="WorkingSet.ImpliesFailure"/>),
    /// minus the target.
    /// </summary>
    public static int CapacityAtTarget(WorkingSet set, int repRangeMin, int targetRir)
    {
        var reserve = WorkingSet.ImpliesFailure(set.Reps, set.Rir, repRangeMin, set.IsFailure) ? 0 : set.Rir;
        return set.Reps + reserve - targetRir;
    }

    /// <summary>
    /// The one load every set of a session used, or null when the sets differ. Reps at different
    /// loads are not comparable set by set, so targets come only from a session done at one load.
    /// </summary>
    public static decimal? CommonLoad(IReadOnlyList<decimal> loadsKg)
    {
        if (loadsKg.Count == 0)
        {
            return null;
        }

        var first = loadsKg[0];
        return loadsKg.All(load => load == first) ? first : null;
    }
}
