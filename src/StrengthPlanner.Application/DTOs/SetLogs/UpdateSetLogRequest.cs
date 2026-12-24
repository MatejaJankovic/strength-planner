using System.ComponentModel.DataAnnotations;
using StrengthPlanner.Domain.Algorithms;

namespace StrengthPlanner.Application.DTOs.SetLogs;

public class UpdateSetLogRequest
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
}
