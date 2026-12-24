namespace StrengthPlanner.Domain.Algorithms;

/// <summary>
/// What the sets of an exercise cost each other, read in both directions: a load for several sets out of a maximum, and a
/// maximum out of a set that was not the first.
///
/// The two have to be exact inverses. With only the first, a lifter who logged four sets exactly as prescribed was planned
/// 3% lighter in every new block: the maximum was read from those sets as if each were a fresh one, and the allowance was
/// taken off it again. Over a year of flat blocks the same bench press went from 95 to 72.5 kg (review of #205).
/// </summary>
public static class SetFatigue
{
    /// <summary>
    /// Share of a fresh set's strength left for set number <paramref name="set"/>, or, for a whole prescription, for its
    /// last one: 1 for the first set, less <see cref="TrainingConstants.SetFatigueAllowance"/> for each one before it.
    /// </summary>
    public static decimal ShareLeft(int set)
    {
        return 1 - TrainingConstants.SetFatigueAllowance * (Math.Max(1, set) - 1);
    }

    /// <summary>
    /// How many sets the load of a week was worked out for. A week that asks for the same reps and reserve as the one before
    /// takes its load over, also when it asks for a set more, so the count is that of the first week of the run. After a range
    /// above <see cref="TrainingConstants.EpleyRepCap"/> any week does: there <see cref="NextWeekLoad"/> goes by the load
    /// itself and not by the maximum. Read by the
    /// count of the current week, an inverse block that adds a set to the same load raised the maximum by 1% per
    /// set with nothing earned, and every block started heavier than the last.
    /// </summary>
    /// <param name="current">What the week asks for.</param>
    /// <param name="earlier">
    /// What the earlier weeks of the block that handed on a load asked for on the same day, newest first, deloads left out.
    /// </param>
    public static int SetsBehindTheLoad(LoadPrescription current, IEnumerable<LoadPrescription> earlier)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(earlier);

        var first = current;
        foreach (var week in earlier)
        {
            if (!week.Matches(first) && week.RepRangeMax <= TrainingConstants.EpleyRepCap)
            {
                break;
            }

            first = week;
        }

        return first.Sets;
    }
}
