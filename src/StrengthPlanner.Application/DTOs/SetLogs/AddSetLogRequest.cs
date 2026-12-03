using System.ComponentModel.DataAnnotations;

namespace StrengthPlanner.Application.DTOs.SetLogs;

public class AddSetLogRequest
{
    [Range(typeof(decimal), "0", "9999", ErrorMessage = "WeightKg must be greater than or equal to zero.")]
    public decimal WeightKg { get; set; }

    [Range(1, 100)]
    public int Reps { get; set; }

    [Range(0, 5)]
    public int Rir { get; set; }

    /// <summary>
    /// Serija izvučena do otkaza. Uz true, RIR mora biti 0 — otkaz po definiciji
    /// znači da nije ostalo nijedno ponavljanje u rezervi; svaka druga vrednost
    /// se odbija sa 400 umesto da se tiho prepiše.
    /// </summary>
    public bool IsFailure { get; set; }

    /// <summary>
    /// The id the set will have, chosen by the phone before it sends. A request repeated with the same id (the
    /// answer to the first one was lost) gets the set that is already there instead of making a second one.
    /// </summary>
    public Guid? Id { get; set; }

    /// <summary>
    /// The exercise the lifter did. A set that waited on the phone while the slot was given another exercise is
    /// refused rather than filed under the wrong one.
    /// </summary>
    public Guid? ExerciseId { get; set; }

    /// <summary>How long ago the set was done, for a set that waited on the phone.</summary>
    public int? AgeSeconds { get; set; }
}
