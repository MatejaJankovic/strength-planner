using StrengthPlanner.Application.DTOs.SetLogs;

namespace StrengthPlanner.Application.DTOs.Mesocycles;

public class ExercisePlanDto
{
    public Guid Id { get; set; }
    public Guid ExerciseId { get; set; }
    public string ExerciseName { get; set; } = string.Empty;

    /// <summary>Vežba koju je ova zamenila samo za ovaj trening („danas umesto …“), ili null.</summary>
    public Guid? ReplacedExerciseId { get; set; }

    /// <inheritdoc cref="ReplacedExerciseId"/>
    public string? ReplacedExerciseName { get; set; }
    public int Order { get; set; }

    /// <summary>Predloženi broj radnih serija — propis pomeren ka ciljnoj zoni volumena.</summary>
    public int TargetSets { get; set; }

    /// <summary>
    /// Broj serija koji propisuju nivo iskustva i periodizacija. Razlika u odnosu na
    /// <see cref="TargetSets"/> je tačno ono što je balansiranje volumena pomerilo.
    /// </summary>
    public int PrescribedSets { get; set; }

    public int RepRangeMin { get; set; }
    public int RepRangeMax { get; set; }
    public int TargetRir { get; set; }
    public decimal? TargetWeightKg { get; set; }

    /// <summary>
    /// Cilj nije došao iz odrađenih serija nego je izveden iz poznatog maksimuma.
    ///
    /// Tako stoji dok za tu vežbu nema odrađenog treninga od koga bi se cilj računao —
    /// najčešće zato što isti dan prethodne nedelje nije završen, ali i kada je maksimum
    /// unet pošto je blok već generisan. Čim taj trening postoji, progresija upisuje broj
    /// koji je vežbač zaista zaradio. Razlika se prikazuje, jer predlog iz procene i predlog
    /// iz odrađenog nisu isto jaka tvrdnja.
    ///
    /// Računa se samo za trening koji tek predstoji: završen i preskočen nose istoriju.
    /// </summary>
    public bool TargetWeightIsEstimate { get; set; }

    /// <summary>
    /// Predlog računat pri čitanju nije izveden iz maksimuma, nego prenet sa poslednje
    /// upisane težine iste vežbe u ovom bloku. Tako se računa za izolaciju u opsegu preko 12
    /// ponavljanja: njene serije većinom ne upisuju procenu, pa bi maksimum na zapisu bio
    /// stariji od onoga što je vežbač već digao. Važi samo uz <see cref="TargetWeightIsEstimate"/>.
    /// </summary>
    public bool TargetWeightIsCarried { get; set; }

    /// <summary>
    /// Prva serija ove vežbe je kalibraciona: ide do otkaza na propisanoj težini
    /// (<see cref="Domain.Algorithms.CalibrationSet"/>). Računa se pri čitanju, pa prati i
    /// auto-deload koji pomeri poslednju trenažnu nedelju.
    /// </summary>
    public bool IsCalibration { get; set; }

    /// <summary>Korak kojim klijent pomera opterećenje za ovu vežbu (kg).</summary>
    public decimal WeightStepKg { get; set; }

    /// <summary>
    /// Sprava na kojoj se vežba izvodi ("Barbell", "Dumbbell", "Machine", "Cable",
    /// "Bodyweight").
    ///
    /// Ekran je čita da bi znao dve stvari koje iz samog broja ne slede: da se kod bučica
    /// unosi težina JEDNE, i da nula kilograma kod vežbe koja se opterećuje spolja nije
    /// mogućnost nego greška u kucanju.
    /// </summary>
    public string Equipment { get; set; } = string.Empty;

    /// <summary>
    /// "Compound" ili "Isolation". Ekran ga čita da bi zagrevanje i spisak ploča predlagao samo
    /// uz složenu vežbu sa šipkom: pregib ili skull crusher se rade lakom ili EZ šipkom, pa
    /// šipka od 20 kg i rampa zagrevanja tu ne bi pomogli nego zavarali. Popunjava se samo na
    /// putanji koju koristi ekran treninga (kao <see cref="Equipment"/>).
    /// </summary>
    public string ExerciseType { get; set; } = string.Empty;

    /// <summary>
    /// The lifter's own note about this exercise (machine settings, a cue), shown every time
    /// the exercise comes up. Null when there is none. Filled with <see cref="Equipment"/>, on
    /// the session endpoint.
    /// </summary>
    public string? ExerciseNote { get; set; }

    /// <summary>
    /// Vežba nosi deo telesne mase, pa je <see cref="TargetWeightKg"/> ono što se DODAJE
    /// (pojas, traka), a 0 znači „sopstvenom masom". Netačno i za vežbu sa telesnom masom
    /// ako profil nema unetu masu: tada se ne zna šta bi se dodavalo.
    /// </summary>
    public bool IsBodyweight { get; set; }

    /// <summary>Koliko kilograma telesne mase ova vežba nosi; 0 za spoljno opterećenje.</summary>
    public decimal BodyweightLoadKg { get; set; }
    public List<SetLogDto> SetLogs { get; set; } = new();

    /// <summary>
    /// This exercise the last time it was done, for a workout that is planned or under way; null for a
    /// workout that is over, where "last time" would be a later one, and for an exercise never done.
    /// </summary>
    public LastPerformanceDto? LastPerformance { get; set; }
}
