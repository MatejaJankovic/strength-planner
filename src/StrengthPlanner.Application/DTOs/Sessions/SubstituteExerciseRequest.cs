using System.ComponentModel.DataAnnotations;

namespace StrengthPlanner.Application.DTOs.Sessions;

/// <summary>Zamena vežbe: za ostatak bloka, ili samo za ovaj trening.</summary>
public class SubstituteExerciseRequest
{
    [Required]
    public Guid ExerciseId { get; set; }

    /// <summary>Samo ovaj trening; ostatak bloka i deload zadržavaju vežbu bloka.</summary>
    public bool ThisSessionOnly { get; set; }
}
