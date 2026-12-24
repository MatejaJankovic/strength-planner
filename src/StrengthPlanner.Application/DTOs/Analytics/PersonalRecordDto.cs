namespace StrengthPlanner.Application.DTOs.Analytics;

public class PersonalRecordDto
{
    public Guid ExerciseId { get; set; }
    public string Exercise { get; set; } = string.Empty;
    public decimal? BestE1Rm { get; set; }
    public DateTime? BestE1RmAt { get; set; }

    /// <summary>
    /// The best maximum was typed by the lifter, not worked out from a set. It is still the best number on file, but
    /// it was entered on that day and not lifted on it.
    /// </summary>
    public bool BestE1RmIsTyped { get; set; }

    public decimal? BestWeight { get; set; }
    public DateTime? BestWeightAt { get; set; }

    /// <summary>
    /// Vežba nosi deo telesne mase, pa su oba rekorda UKUPNO opterećenje (telo + dodato).
    /// Zgib bez pojasa bi kao „najveća težina" inače prijavio 0 kg, dok mu e1RM stoji na
    /// 120 — dva broja u istom redu, u različitim jedinicama.
    /// </summary>
    public bool IsBodyweight { get; set; }
}
