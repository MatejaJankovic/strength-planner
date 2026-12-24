using StrengthPlanner.Domain.Algorithms;

namespace StrengthPlanner.Domain.Entities;

/// <summary>
/// Planirana vežba u treningu: rep-opseg, ciljni broj serija i RIR, te
/// preporučeno opterećenje koje popunjava algoritam (double progression + auto-regulacija).
/// </summary>
public class ExercisePlan
{
    public Guid Id { get; set; }

    public Guid WorkoutSessionId { get; set; }
    public WorkoutSession WorkoutSession { get; set; } = null!;

    public Guid ExerciseId { get; set; }
    public Exercise Exercise { get; set; } = null!;

    public int Order { get; set; }

    // Predlog koji korisnik vidi: propis nedelje pomeren tako da nedelja padne u ciljnu
    // zonu volumena za mišiće koje vežba pogađa.
    public int TargetSets { get; set; }

    // Šta nivo iskustva i periodizacija propisuju za ovu nedelju, pre balansiranja
    // volumena. Sidro oko koga se predlog pomera i mera koliko je pomeren — zato se
    // upisuje samo kada se propis stvarno menja (generisanje bloka, deload).
    public int PrescribedSets { get; set; }

    /// <summary>
    /// Najviše serija do kojih balansiranje sme da podigne ovu vežbu, onako kako je važilo kad je blok napravljen.
    ///
    /// Pamti se uz plan, jer se predlog računa ponovo posle svakog završenog treninga: sa granicom pročitanom iz
    /// pravila, njena promena bi prekrojila blok koji je u toku. Zatečeni planovi imaju 6, koliko je tada važilo za
    /// svaku vežbu.
    /// </summary>
    public int MaxSets { get; set; } = WeeklySetAllocation.MaxSetsPerExercise;

    public int RepRangeMin { get; set; }
    public int RepRangeMax { get; set; }

    /// <summary>
    /// Osnovni opseg ponavljanja bloka za ovu vežbu, pre pomeraja koji nosi nedelja.
    ///
    /// Za ugrađen šablon je to opseg cilja i svaka vežba ga deli. Lični šablon daje svaki
    /// svoj, pa se iz plana više ne može pogoditi koji je - a treba: kada umor povuče
    /// deload ranije, oslobođena nedelja preuzima propis žrtvovane, i taj propis se računa
    /// iz osnove. Pomeraj se ne da obrnuti jer <see cref="Domain.Algorithms.Periodization"/>
    /// opseg i odseca na granice, pa se osnova pamti umesto da se izvodi.
    /// </summary>
    public int BaseRepRangeMin { get; set; }

    /// <inheritdoc cref="BaseRepRangeMin"/>
    public int BaseRepRangeMax { get; set; }

    /// <summary>
    /// Trajanje serije, za vežbu na vreme; null kad je propis u ponavljanjima. Uz njega su opsezi ponavljanja i
    /// ciljni RIR nula. Jedinicu plana kaže ovo polje, a ne tip vežbe: trening koji je počet pre nego što je plank
    /// postao vežba na vreme završava se u ponavljanjima. Osnovu ne pamti, jer periodizacija trajanje ne pomera.
    /// </summary>
    public int? SecondsMin { get; set; }

    /// <inheritdoc cref="SecondsMin"/>
    public int? SecondsMax { get; set; }

    public int TargetRir { get; set; } // ciljni RIR; RPE = 10 - RIR
    public decimal? TargetWeightKg { get; set; } // preporučeno opterećenje; puni ga algoritam

    /// <summary>
    /// Vežba koju je ova zamenila samo za ovaj trening, ili null. Mesto u danu i dalje pripada njoj: u
    /// ostalim treninzima bloka je ona, zamena do kraja bloka i uklanjanje traže mesto po njoj, a vraćanje
    /// na nju poništava zamenu.
    /// </summary>
    public Guid? ReplacedExerciseId { get; set; }
    public Exercise? ReplacedExercise { get; set; }

    /// <summary>
    /// Ciljna težina zamenjene vežbe u trenutku zamene. Vraća se kad se zamena poništi, jer je težina
    /// zamenske vežbe druga, a ova je zarađena progresijom.
    /// </summary>
    public decimal? ReplacedTargetWeightKg { get; set; }

    public ICollection<SetLog> SetLogs { get; set; } = new List<SetLog>();
}
