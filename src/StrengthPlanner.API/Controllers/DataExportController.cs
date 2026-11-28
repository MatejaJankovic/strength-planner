using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;

namespace StrengthPlanner.API.Controllers;

/// <summary>Kopija podataka prijavljenog korisnika, kao fajl.</summary>
[ApiController]
[Route("api/auth")]
public class DataExportController : AuthorizedControllerBase
{
    public const string FileName = "strength-planner-podaci.json";

    // Nabrajanja se pišu rečima, da fajl bude čitljiv i bez koda aplikacije.
    private static readonly JsonSerializerOptions FileFormat = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IDataExportService _export;

    public DataExportController(IDataExportService export)
    {
        _export = export;
    }

    [EnableRateLimiting("auth")]
    [HttpGet("export")]
    public async Task<IActionResult> Export(CancellationToken cancellationToken)
    {
        try
        {
            var data = await _export.ExportAsync(GetUserId(), cancellationToken);
            return File(JsonSerializer.SerializeToUtf8Bytes(data, FileFormat), "application/json", FileName);
        }
        catch (AuthException ex)
        {
            return NotFound(new { errors = ex.Errors });
        }
    }
}
