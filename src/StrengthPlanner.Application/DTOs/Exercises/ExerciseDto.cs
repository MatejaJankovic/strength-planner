namespace StrengthPlanner.Application.DTOs.Exercises;

public class ExerciseDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Equipment { get; set; } = string.Empty;
    public bool IsCustom { get; set; }

    /// <summary>
    /// Vežbač je arhivirao svoju vežbu: ne nudi se, a u spisku ostaje zbog naziva u istoriji i šablonima.
    /// </summary>
    public bool IsArchived { get; set; }

    /// <summary>
    /// Sopstvena vežba je u nekom planu ili šablonu, pa joj se tip više ne menja: po njemu su već propisani
    /// opsezi. Za sistemsku vežbu je uvek false.
    /// </summary>
    public bool IsInUse { get; set; }

    /// <summary>Korak opterećenja koji se stvarno primenjuje (korisnički override ili podrazumevani).</summary>
    public decimal WeightStepKg { get; set; }

    /// <summary>Korak izveden iz sprave — vrednost na koju "Vrati podrazumevano" resetuje.</summary>
    public decimal DefaultWeightStepKg { get; set; }

    /// <summary>True kada korisnik ima sopstveni korak za ovu vežbu.</summary>
    public bool IsWeightStepOverridden { get; set; }

    /// <summary>
    /// Vežba nosi deo telesne mase, pa se opterećenje vodi kao DODATO, a maksimum se ne
    /// unosi ručno - procenjuje se iz odrađenih serija.
    /// </summary>
    public bool IsBodyweight { get; set; }

    public List<MuscleContributionDto> Muscles { get; set; } = new();
}
