namespace StrengthPlanner.Application.DTOs.Analytics;

public class E1RmTrendPointDto
{
    public decimal ValueKg { get; set; }
    public DateTime RecordedAt { get; set; }

    /// <summary>The value was typed by the lifter, not worked out from a set.</summary>
    public bool IsTyped { get; set; }
}
