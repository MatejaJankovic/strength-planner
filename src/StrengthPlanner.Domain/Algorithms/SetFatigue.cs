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
}
