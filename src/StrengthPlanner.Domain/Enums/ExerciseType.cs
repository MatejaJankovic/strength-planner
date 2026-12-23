namespace StrengthPlanner.Domain.Enums;

public enum ExerciseType
{
    Compound,
    Isolation,

    /// <summary>
    /// Held or carried for time (a plank, a farmer's walk): prescribed and logged in seconds. It has no
    /// repetitions, so nothing that reads repetitions may read it: no estimated maximum, no load progression, no
    /// part in the fatigue score or in the comparison of strength. Its sets count toward weekly volume.
    /// </summary>
    Timed
}
