using StrengthPlanner.Application.DTOs.Sessions;

namespace StrengthPlanner.Application.DTOs.Mesocycles;

public class WorkoutSessionDto
{
    public Guid Id { get; set; }
    public int WeekNumber { get; set; }
    public bool IsDeload { get; set; }

    /// <summary>Deload koji je uveden procenom umora, a ne planom.</summary>
    public bool IsAutoDeload { get; set; }

    /// <summary>
    /// The week asks for more than the last one: not a deload, and not a block that only maintains. Filled only when
    /// one session is read, because only the workout screen gives advice from it.
    /// </summary>
    public bool AsksForMore { get; set; }
    public string DayLabel { get; set; } = string.Empty;

    /// <summary>The day the plan gave this workout, which is not necessarily the day it was done.</summary>
    public DateTime? Date { get; set; }

    /// <summary>
    /// When a completed workout was done (<c>HistoryDate.DoneAt</c>, the rule the history uses too). Null for every other status. Filled on the plan endpoints, whose list shows it, and
    /// not on the session endpoint.
    /// </summary>
    public DateTime? DoneAt { get; set; }

    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// The lifter's note about this workout; null when there is none. Filled on the session endpoint
    /// the workout screen reads, not on the plan and macrocycle endpoints, which build this DTO too.
    /// </summary>
    public string? Note { get; set; }

    /// <summary>Set only for a finished workout: whether it can still be corrected.</summary>
    public SessionCorrectionDto? Correction { get; set; }
    public List<ExercisePlanDto> ExercisePlans { get; set; } = new();
}
