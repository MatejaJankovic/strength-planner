using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrengthPlanner.Application.DTOs.Analytics;
using StrengthPlanner.Application.Interfaces;

namespace StrengthPlanner.API.Controllers;

[Authorize]
[ApiController]
[Route("api/analytics")]
public class AnalyticsController : AuthorizedControllerBase
{
    private readonly IVolumeService _volumeService;
    private readonly IAnalyticsService _analyticsService;

    public AnalyticsController(IVolumeService volumeService, IAnalyticsService analyticsService)
    {
        _volumeService = volumeService;
        _analyticsService = analyticsService;
    }

    /// <summary>Vraća nedeljni volumen po mišićnoj grupi.</summary>
    [HttpGet("volume")]
    [ProducesResponseType(typeof(IReadOnlyList<WeeklyVolumeDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetWeeklyVolume(
        [FromQuery] Guid mesocycleId,
        [FromQuery(Name = "week")] int weekNumber,
        CancellationToken cancellationToken)
    {
        var volume = await _volumeService.GetWeeklyVolumeAsync(GetUserId(), mesocycleId, weekNumber, cancellationToken);
        return Ok(volume);
    }

    /// <summary>Vraća naučene MEV/MRV granice na podrazumevane vrednosti.</summary>
    [HttpPost("volume/landmarks/reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResetVolumeLandmarks(CancellationToken cancellationToken)
    {
        await _volumeService.ResetLandmarksAsync(GetUserId(), cancellationToken);
        return NoContent();
    }

    /// <summary>Vežbe koje imaju bar jedan maksimum, od poslednje rađene.</summary>
    [HttpGet("e1rm")]
    [ProducesResponseType(typeof(IReadOnlyList<E1RmExerciseDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetE1rmExercises(CancellationToken cancellationToken)
    {
        return Ok(await _analyticsService.GetE1rmExercisesAsync(GetUserId(), cancellationToken));
    }

    /// <summary>Vraća e1RM trend za vežbu.</summary>
    [HttpGet("e1rm/{exerciseId:guid}")]
    [ProducesResponseType(typeof(IReadOnlyList<E1RmTrendPointDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetE1rmTrend(Guid exerciseId, CancellationToken cancellationToken)
    {
        var trend = await _analyticsService.GetE1rmTrendAsync(GetUserId(), exerciseId, cancellationToken);
        return Ok(trend);
    }

    /// <summary>Vraća ukupnu tonažu po nedeljama mezociklusa.</summary>
    [HttpGet("tonnage")]
    [ProducesResponseType(typeof(IReadOnlyList<WeeklyTonnageDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetWeeklyTonnage(
        [FromQuery] Guid mesocycleId,
        CancellationToken cancellationToken)
    {
        var tonnage = await _analyticsService.GetWeeklyTonnageAsync(GetUserId(), mesocycleId, cancellationToken);
        return Ok(tonnage);
    }

    /// <summary>Šta je blok doneo: treninzi, tonaža, promena procene maksimuma i rekordi.</summary>
    [HttpGet("block-summary")]
    [ProducesResponseType(typeof(BlockSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBlockSummary(
        [FromQuery] Guid mesocycleId,
        CancellationToken cancellationToken)
    {
        return Ok(await _analyticsService.GetBlockSummaryAsync(GetUserId(), mesocycleId, cancellationToken));
    }

    /// <summary>
    /// Tonaža i serije po kalendarskim nedeljama kroz sve planove i blokove. <c>weeks</c> je koliko
    /// nedelja unazad od tekuće (do 520); 0 ili izostavljeno je cela istorija.
    /// </summary>
    // Deset godina: dalje od toga serija nema, a granica sprečava upit sa besmisleno velikim opsegom.
    private const int MaxTrendWeeks = 520;

    [HttpGet("trend")]
    [ProducesResponseType(typeof(TrendDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTrend(
        [FromQuery] int weeks = 0,
        CancellationToken cancellationToken = default)
    {
        var trend = await _analyticsService.GetTrendAsync(
            GetUserId(),
            weeks <= 0 ? null : Math.Min(weeks, MaxTrendWeeks),
            cancellationToken);
        return Ok(trend);
    }

    /// <summary>Vraća personal records po vežbi.</summary>
    [HttpGet("prs")]
    [ProducesResponseType(typeof(IReadOnlyList<PersonalRecordDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPersonalRecords(CancellationToken cancellationToken)
    {
        var records = await _analyticsService.GetPersonalRecordsAsync(GetUserId(), cancellationToken);
        return Ok(records);
    }
}
