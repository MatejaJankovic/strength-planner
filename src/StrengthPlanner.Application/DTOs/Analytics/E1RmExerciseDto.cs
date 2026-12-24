namespace StrengthPlanner.Application.DTOs.Analytics;

/// <summary>An exercise with at least one maximum on file, for the menu of the e1RM trend.</summary>
public class E1RmExerciseDto
{
    public Guid ExerciseId { get; set; }
    public string Exercise { get; set; } = string.Empty;
}
