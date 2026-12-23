namespace StrengthPlanner.Application.DTOs.Analytics;

/// <summary>Šta je jedan blok doneo: treninzi, tonaža, promena procene po vežbi i rekordi.</summary>
public class BlockSummaryDto
{
    public Guid MesocycleId { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>Nijedan trening bloka više ne čeka niti je u toku.</summary>
    public bool IsFinished { get; set; }

    /// <summary>Plan ima još blokova posle ovog.</summary>
    public bool HasNextBlock { get; set; }

    public int CompletedSessions { get; set; }
    public int SkippedSessions { get; set; }
    public int TotalSessions { get; set; }

    public int SetCount { get; set; }

    /// <summary>Težina puta ponavljanja kroz ceo blok, sa delom telesne mase i sa deload-om.</summary>
    public decimal TonnageKg { get; set; }

    /// <summary>Vežbe čija se procena vidi u bar dve trenažne nedelje, od najvećeg rasta ka padu.</summary>
    public List<BlockExerciseProgressDto> Exercises { get; set; } = new();

    /// <summary>Vežbe na kojima je u bloku oboren maksimum od pre njega.</summary>
    public List<BlockRecordDto> Records { get; set; } = new();
}

/// <summary>Procenjeni maksimum vežbe u prvoj i poslednjoj trenažnoj nedelji bloka koja ga ima.</summary>
public class BlockExerciseProgressDto
{
    public Guid ExerciseId { get; set; }
    public string Exercise { get; set; } = string.Empty;

    /// <summary>Procena je ukupno opterećenje, sa telesnom masom.</summary>
    public bool IsBodyweight { get; set; }
    public int FirstWeek { get; set; }
    public decimal FirstKg { get; set; }
    public int LastWeek { get; set; }
    public decimal LastKg { get; set; }
    public decimal ChangePercent { get; set; }
}

/// <summary>Rekord iz bloka i maksimum koji je oborio.</summary>
public class BlockRecordDto
{
    public Guid ExerciseId { get; set; }
    public string Exercise { get; set; } = string.Empty;
    public decimal ValueKg { get; set; }
    public decimal PreviousKg { get; set; }
}
