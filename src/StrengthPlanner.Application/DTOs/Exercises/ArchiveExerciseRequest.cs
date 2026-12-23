using System.ComponentModel.DataAnnotations;

namespace StrengthPlanner.Application.DTOs.Exercises;

/// <summary>Sklanja sopstvenu vežbu iz ponude ili je vraća. Polje je obavezno: izostavljeno bi značilo vraćanje.</summary>
public class ArchiveExerciseRequest
{
    [Required]
    public bool? Archived { get; set; }
}
