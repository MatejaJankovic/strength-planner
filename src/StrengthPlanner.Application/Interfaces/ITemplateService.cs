using StrengthPlanner.Application.DTOs.Templates;
using StrengthPlanner.Domain.Enums;

namespace StrengthPlanner.Application.Interfaces;

public interface ITemplateService
{
    /// <summary>
    /// Ugrađeni šabloni, prilagođeni korisnikovom profilu: dani su skraćeni na njegov
    /// nivo iskustva, a šablon koji odgovara broju njegovih trenažnih dana je označen.
    /// </summary>
    Task<IReadOnlyList<WorkoutTemplateDto>> GetForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Ugrađeni šablon kao polazište za lični: vežbe, serije i opsezi koje bi blok sa ovim ciljem
    /// propisao ovom korisniku u baznoj nedelji. Ništa se ne upisuje; korisnik kopiju prvo menja, pa čuva.
    /// Vraća null ako takvog ugrađenog šablona nema.
    /// </summary>
    Task<SaveCustomTemplateRequest?> CopyBuiltInAsync(
        Guid userId,
        string templateKey,
        Goal goal,
        CancellationToken cancellationToken = default);
}
