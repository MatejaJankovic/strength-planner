using StrengthPlanner.Application.DTOs.Mesocycles;

namespace StrengthPlanner.Application.DTOs.Analytics;

/// <summary>Šta je jedan blok doneo: treninzi, tonaža, promena snage po vežbi i rekordi.</summary>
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

    /// <summary>Vežbe sa uporedivim serijama u bar dve trenažne nedelje, od najvećeg rasta ka padu.</summary>
    public List<BlockExerciseProgressDto> Exercises { get; set; } = new();

    /// <summary>Koliko vežbi nema dve uporedive serije, pa promena ne može da se izmeri.</summary>
    public int NotComparable { get; set; }

    /// <summary>Vežbe čija je najbolja serija bloka oborila maksimum koji je do nje važio.</summary>
    public List<BlockRecordDto> Records { get; set; } = new();
}

/// <summary>Dve uporedive serije iste vežbe, iz dve najudaljenije nedelje bloka koje ih imaju.</summary>
public class BlockExerciseProgressDto
{
    public Guid ExerciseId { get; set; }
    public string Exercise { get; set; } = string.Empty;
    public int FirstWeek { get; set; }
    public required LastSetDto First { get; set; }
    public int LastWeek { get; set; }
    public required LastSetDto Last { get; set; }
    public decimal ChangePercent { get; set; }
}

/// <summary>Rekord iz bloka i maksimum koji je oborio.</summary>
public class BlockRecordDto
{
    public Guid ExerciseId { get; set; }
    public string Exercise { get; set; } = string.Empty;
    public decimal ValueKg { get; set; }

    /// <summary>Najveći maksimum do te serije: od pre bloka, upisan rukom ili iz test-serije dok je blok trajao.</summary>
    public decimal PreviousKg { get; set; }
}
