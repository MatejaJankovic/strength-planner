using System.ComponentModel.DataAnnotations;
using StrengthPlanner.Domain.Algorithms;

namespace StrengthPlanner.Application.DTOs.SetLogs;

public class AddSetLogRequest
{
    [Range(typeof(decimal), "0", "1000", ErrorMessage = "WeightKg must be between 0 and 1000.")]
    public decimal WeightKg { get; set; }

    /// <summary>Ponavljanja; nula samo uz <see cref="Seconds"/>.</summary>
    [Range(0, 100)]
    public int Reps { get; set; }

    /// <summary>
    /// Trajanje, za plan propisan u sekundama; tada su ponavljanja i RIR nula. Koju jedinicu serija nosi odlučuje
    /// plan, pa servis odbija drugu.
    /// </summary>
    [Range(1, TrainingConstants.MaxHoldSeconds)]
    public int? Seconds { get; set; }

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
