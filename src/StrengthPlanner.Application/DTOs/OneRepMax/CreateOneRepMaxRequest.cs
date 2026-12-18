using System.ComponentModel.DataAnnotations;

namespace StrengthPlanner.Application.DTOs.OneRepMax;

public class CreateOneRepMaxRequest
{
    [Required]
    public Guid ExerciseId { get; set; }

    [Range(typeof(decimal), "0.01", "1000", ErrorMessage = "ValueKg must be greater than zero and at most 1000.")]
    public decimal ValueKg { get; set; }
}
