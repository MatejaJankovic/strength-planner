namespace StrengthPlanner.Domain.Algorithms;

/// <summary>
/// When a set was done, for a set that reaches the server later than it was lifted.
///
/// The phone says how old the set is and not what time it was: a phone with a wrong clock still measures how long
/// ago something happened, and the server's clock then places it.
/// </summary>
public static class LoggedSetTime
{
    /// <summary>
    /// The moment the set was done. No age means now; a negative age is now, and one older than
    /// <see cref="TrainingConstants.MaxLoggedSetAge"/> counts as that old.
    /// </summary>
    public static DateTime PerformedAt(DateTime nowUtc, int? ageSeconds)
    {
        if (ageSeconds is not > 0)
        {
            return nowUtc;
        }

        var age = TimeSpan.FromSeconds(ageSeconds.Value);
        return nowUtc - (age < TrainingConstants.MaxLoggedSetAge ? age : TrainingConstants.MaxLoggedSetAge);
    }
}
