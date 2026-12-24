namespace StrengthPlanner.Application.DTOs.Mesocycles;

/// <summary>
/// The same exercise the last time it was done, in a completed workout: the number to beat on the card
/// ("Prošli put: 77,5 kg × 10, 9, 8, 8"), and the reps to aim at in each set today when the load is the
/// same (see <c>SetRepTargets</c>).
/// </summary>
public class LastPerformanceDto
{
    /// <summary>When the last of those sets was lifted.</summary>
    public DateTime PerformedAt { get; set; }

    /// <summary>The sets, in order.</summary>
    public List<LastSetDto> Sets { get; set; } = new();

    /// <summary>The one load every set used, or null when the sets differ.</summary>
    public decimal? CommonLoadKg { get; set; }

    /// <summary>
    /// Reps to aim at in each of today's sets, valid only at <see cref="CommonLoadKg"/>; null when
    /// the sets used different loads.
    /// </summary>
    public List<int>? TargetReps { get; set; }
}

/// <summary>One set of the last performance.</summary>
public class LastSetDto
{
    public decimal WeightKg { get; set; }
    public int Reps { get; set; }

    /// <summary>How long the set was held, in seconds; null for a set of repetitions.</summary>
    public required int? Seconds { get; set; }

    public int Rir { get; set; }
    public bool IsFailure { get; set; }

    /// <summary>Body mass the set carried; above zero, the weight is what was added (TM + 5 kg).</summary>
    public decimal BodyweightLoadKg { get; set; }
}
