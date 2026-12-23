using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using StrengthPlanner.Application.DTOs.Templates;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Domain.Enums;

namespace StrengthPlanner.API.Controllers;

[ApiController]
[Route("api/templates")]
public class TemplatesController : AuthorizedControllerBase
{
    private readonly ITemplateService _templateService;

    public TemplatesController(ITemplateService templateService)
    {
        _templateService = templateService;
    }

    /// <summary>
    /// Vraća ugrađene trening šablone, skraćene na nivo iskustva iz profila, sa oznakom
    /// onog koji odgovara broju trenažnih dana.
    /// </summary>
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        return Ok(await _templateService.GetForUserAsync(GetUserId(), cancellationToken));
    }

    /// <summary>
    /// Ugrađeni šablon spreman za izmenu i čuvanje kao lični, sa brojevima koje bi blok sa tim ciljem
    /// propisao. Ne upisuje ništa.
    /// </summary>
    [Authorize]
    [HttpGet("{key}/copy")]
    [ProducesResponseType(typeof(SaveCustomTemplateRequest), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Copy(
        string key,
        // Bez BindRequired bi izostavljen cilj bio nula, a nula je snaga.
        [FromQuery, BindRequired] Goal goal,
        CancellationToken cancellationToken)
    {
        // Vrednost van nabrajanja prolazi vezivanje modela kao broj.
        if (!Enum.IsDefined(goal))
        {
            return BadRequest();
        }

        var copy = await _templateService.CopyBuiltInAsync(GetUserId(), key, goal, cancellationToken);

        return copy is null ? NotFound() : Ok(copy);
    }
}
