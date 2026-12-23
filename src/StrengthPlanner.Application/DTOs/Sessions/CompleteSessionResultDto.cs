namespace StrengthPlanner.Application.DTOs.Sessions;

public class CompleteSessionResultDto
{
    public Guid SessionId { get; set; }
    public string Status { get; set; } = string.Empty;
    public List<CompletedExerciseSummaryDto> Exercises { get; set; } = new();

    /// <summary>Zbir ovog treninga; prazno kad u njemu nema nijedne serije.</summary>
    public WorkoutTotalsDto? Totals { get; set; }

    /// <summary>
    /// Zbir poslednjeg odrađenog treninga istog dana iz ranije nedelje istog bloka. Prazno kad ga nema, i u
    /// deload nedelji, koja je namerno lakša, i kad ovaj trening nema serija.
    /// </summary>
    public WorkoutTotalsDto? PreviousTotals { get; set; }

    /// <summary>
    /// Broj nedelje kad je sledeći trening ovog dana u deload-u; inače prazno. Preskočen trening nije sledeći.
    /// </summary>
    public int? NextDeloadWeek { get; set; }

    /// <summary>
    /// Predlozi serija koje je ovaj trening pomerio u treninzima koji u istoj nedelji tek
    /// predstoje. Prazno kada nedelja i dalje pada u ciljnu zonu volumena.
    /// </summary>
    public List<SetAdjustmentDto> VolumeAdjustments { get; set; } = new();

    /// <summary>Popunjeno samo kada je ovaj trening zatvorio nedelju i pokrenuo deload.</summary>
    public AutoDeloadDto? AutoDeload { get; set; }

    /// <summary>Popunjeno kada je ovaj trening zatvorio blok i otvorio sledeći iz plana.</summary>
    public MacrocycleAdvanceDto? NextBlock { get; set; }
}

/// <summary>Šta trening sabira: serije, tonažu i trajanje.</summary>
public class WorkoutTotalsDto
{
    /// <summary>Nedelja bloka iz koje je trening.</summary>
    public int WeekNumber { get; set; }

    public int SetCount { get; set; }

    /// <summary>Težina puta ponavljanja, sa delom telesne mase, kao u analitici.</summary>
    public decimal TonnageKg { get; set; }

    /// <summary>Od prve do poslednje serije; prazno kad se iz serija ne vidi.</summary>
    public int? DurationMinutes { get; set; }
}

/// <summary>
/// Jedan predlog serija koji je balansiranje pomerilo: ka ciljnoj zoni nedelje, ili ispod
/// granice serija po treningu.
/// </summary>
public class SetAdjustmentDto
{
    /// <summary>Trening u kome je predlog promenjen.</summary>
    public Guid SessionId { get; set; }

    /// <summary>Oznaka tog dana, npr. "Push".</summary>
    public string DayLabel { get; set; } = string.Empty;

    public string ExerciseName { get; set; } = string.Empty;

    /// <summary>Predlog pre izmene — ono što je korisnik do sada video.</summary>
    public int FromSets { get; set; }

    /// <summary>Predlog koji sada važi.</summary>
    public int ToSets { get; set; }

    /// <summary>Mišićna grupa čiji volumen najbolje objašnjava izmenu.</summary>
    public string? Muscle { get; set; }

    /// <summary>
    /// Šta je tražilo izmenu: "WeeklyTarget" (nedeljni cilj) ili "SessionCeiling" (jedan
    /// trening bi nosio previše serija tog mišića). Prazno kada izmenu ne objašnjava nijedan
    /// mišić.
    /// </summary>
    public string? Reason { get; set; }
}

/// <summary>Prelazak na sledeći blok dugoročnog plana.</summary>
public class MacrocycleAdvanceDto
{
    public string PlanName { get; set; } = string.Empty;
    public int BlockOrder { get; set; }
    public int BlockCount { get; set; }

    /// <summary>Cilj novog bloka ("Strength" ili "Hypertrophy").</summary>
    public string Goal { get; set; } = string.Empty;

    public Guid MesocycleId { get; set; }
    public string MesocycleName { get; set; } = string.Empty;
}

/// <summary>Deload koji je uvela procena umora, a ne kalendar.</summary>
public class AutoDeloadDto
{
    /// <summary>Nedelja iz koje je umor izračunat.</summary>
    public int TriggeredByWeek { get; set; }

    /// <summary>Nedelja koja je pretvorena u deload.</summary>
    public int DeloadWeek { get; set; }

    /// <summary>Ocena umora, 0 (odmoran) do 1.20 (svih pet signala na maksimumu).</summary>
    public decimal FatigueScore { get; set; }

    /// <summary>
    /// Nedelja u kojoj je planirani deload otpao, jer mezociklus nosi samo jedan;
    /// null kada planiranog deload-a nije ni bilo ili je već započet.
    /// </summary>
    public int? PlannedDeloadReleasedWeek { get; set; }
}
