using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrengthPlanner.Application.DTOs.Exercises;
using StrengthPlanner.Application.DTOs.Notes;
using StrengthPlanner.Application.Interfaces;

namespace StrengthPlanner.API.Controllers;

[Authorize]
[ApiController]
[Route("api/exercises")]
public class ExercisesController : AuthorizedControllerBase
{
    private readonly IExerciseService _exerciseService;
    private readonly IWorkoutNoteService _notes;

    public ExercisesController(IExerciseService exerciseService, IWorkoutNoteService notes)
    {
        _exerciseService = exerciseService;
        _notes = notes;
    }

    /// <summary>Katalog vežbi vidljivih korisniku (sistemske + njegove custom).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ExerciseDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var exercises = await _exerciseService.GetAllAsync(GetUserId(), cancellationToken);
        return Ok(exercises);
    }

    /// <summary>Kreira korisničku (custom) vežbu.</summary>
    /// <remarks>
    /// Primer body-ja:
    /// { "name": "Hack Squat", "type": "Compound", "equipment": "Machine",
    ///   "muscles": [ { "muscleGroup": "Quads", "contribution": 1.0 },
    ///                { "muscleGroup": "Glutes", "contribution": 0.5 } ] }
    /// </remarks>
    [HttpPost]
    [ProducesResponseType(typeof(ExerciseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateCustom(
        CreateExerciseRequest request,
        CancellationToken cancellationToken)
    {
        var exercise = await _exerciseService.CreateCustomAsync(GetUserId(), request, cancellationToken);
        return CreatedAtAction(nameof(GetAll), new { }, exercise);
    }

    /// <summary>Menja sopstvenu vežbu; telo je isto kao pri pravljenju i zamenjuje je u celosti.</summary>
    [HttpPut("{exerciseId:guid}")]
    [ProducesResponseType(typeof(ExerciseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateCustom(
        Guid exerciseId,
        CreateExerciseRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _exerciseService.UpdateCustomAsync(GetUserId(), exerciseId, request, cancellationToken));
    }

    /// <summary>Sklanja sopstvenu vežbu iz ponude ili je vraća.</summary>
    [HttpPut("{exerciseId:guid}/archived")]
    [ProducesResponseType(typeof(ExerciseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetArchived(
        Guid exerciseId,
        ArchiveExerciseRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _exerciseService.SetArchivedAsync(
            GetUserId(),
            exerciseId,
            request.Archived!.Value,
            cancellationToken));
    }

    /// <summary>Postavlja korisnički korak opterećenja za vežbu (null vraća podrazumevani).</summary>
    [HttpPut("{exerciseId:guid}/weight-step")]
    [ProducesResponseType(typeof(ExerciseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetWeightStep(
        Guid exerciseId,
        UpdateWeightStepRequest request,
        CancellationToken cancellationToken)
    {
        var exercise = await _exerciseService.SetWeightStepAsync(
            GetUserId(),
            exerciseId,
            request.WeightStepKg,
            cancellationToken);

        return Ok(exercise);
    }

    /// <summary>
    /// Postavlja ili briše korisnikovu belešku uz vežbu (podešavanje sprave, napomena). Prikazuje se
    /// pri svakom treningu te vežbe.
    /// </summary>
    [HttpPut("{exerciseId:guid}/note")]
    [ProducesResponseType(typeof(NoteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetNote(
        Guid exerciseId,
        SetNoteRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _notes.SetExerciseNoteAsync(GetUserId(), exerciseId, request.Note, cancellationToken));
    }

    /// <summary>Nazivi mišićnih grupa (za formu dodavanja vežbe).</summary>
    [HttpGet("muscle-groups")]
    [ProducesResponseType(typeof(IReadOnlyList<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMuscleGroups(CancellationToken cancellationToken)
    {
        var muscleGroups = await _exerciseService.GetMuscleGroupNamesAsync(cancellationToken);
        return Ok(muscleGroups);
    }
}
