namespace StrengthPlanner.Domain.Algorithms;

/// <summary>
/// When a workout's best estimate is a new personal record.
///
/// A maximum is stored with two decimals (<see cref="TrainingConstants.OneRepMaxDecimals"/>), and an
/// estimate is not: 40 kg × 7 reads 49.333… kg by Epley and is stored as 49.33. Comparing the raw
/// estimate with the stored record made the same set, lifted again a week later, "beat" itself by
/// three thousandths of a kilogram and earn a record badge (report G2). Both sides are therefore
/// compared at the precision a record has, and the estimate is stored at that precision too, so the
/// database and an in-memory comparison cannot disagree.
/// </summary>
public static class PersonalRecord
{
    /// <summary>An estimate as it is stored: rounded half away from zero, the way PostgreSQL rounds a numeric.</summary>
    public static decimal AsStored(decimal estimateKg)
    {
        return Math.Round(estimateKg, TrainingConstants.OneRepMaxDecimals, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Whether <paramref name="estimateKg"/> beats <paramref name="previousBestKg"/>. No previous record
    /// means no record to beat: the first estimate of an exercise is a starting point, not a record.
    /// </summary>
    public static bool IsNew(decimal estimateKg, decimal? previousBestKg)
    {
        return previousBestKg.HasValue && AsStored(estimateKg) > AsStored(previousBestKg.Value);
    }
}
