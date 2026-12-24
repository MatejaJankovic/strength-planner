using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;

namespace StrengthPlanner.Domain.Entities;

/// <summary>
/// Vežba — sistemska (IsCustom = false, CreatedByUserId = null) ili korisnička.
/// </summary>
public class Exercise
{
    public Guid Id { get; set; }

    public string Name { get; set; } = null!;
    public ExerciseType Type { get; set; }
    public string Equipment { get; set; } = null!;
    public bool IsCustom { get; set; }
    public Guid? CreatedByUserId { get; set; }

    // Vežbač je sklonio svoju vežbu iz ponude. Red ostaje, jer ga čitaju odrađeni treninzi, planovi i
    // šabloni u kojima vežba već jeste. Sistemska vežba se ne arhivira: katalog je zajednički.
    public bool IsArchived { get; set; }

    // Podrazumevani korak opterećenja za ovu vežbu (izveden iz sprave pri seed-u).
    // Korisnik ga može pregaziti kroz UserExerciseSetting.
    public decimal WeightStepKg { get; set; } = TrainingConstants.WeightStepKg;

    // Koliki deo telesne mase vežba podiže: 1.0 zgib, 0.64 sklek, 0 sve sa spoljnim
    // opterećenjem. Iz njega i mase iz profila izlazi opterećenje koje vežba zaista nosi.
    public decimal BodyweightShare { get; set; }

    // Da li složena vežba podnosi opseg snage (3–6). Vežbe na jednoj nozi, sa nestabilnim
    // uslovima ili bez načina da se doda opterećenje ostaju u bloku snage pomoćni rad na
    // 8–12 (GoalPrescriptions.CarriesTheGoalRange). Korisnička vežba podrazumevano podnosi.
    public bool SuitsLowReps { get; set; } = true;

    // Najviše serija po treningu van bloka snage, za vežbu koja zamara više nego što gradi (mrtvo dizanje). Null znači
    // da vežba nema svoju granicu, kao i svaka korisnička.
    public int? MaxSets { get; set; }

    // Frakcioni doprinos mišićnim grupama (primarna 1.0, sekundarna 0.5).
    public ICollection<ExerciseMuscle> Muscles { get; set; } = new List<ExerciseMuscle>();

    // Obrnute veze.
    public ICollection<ExercisePlan> ExercisePlans { get; set; } = new List<ExercisePlan>();
    public ICollection<OneRepMaxRecord> OneRepMaxRecords { get; set; } = new List<OneRepMaxRecord>();
}
