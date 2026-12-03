using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StrengthPlanner.Application.DTOs.Auth;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;

namespace StrengthPlanner.API.Controllers;

/// <summary>
/// Signing in with a passkey, and the passkeys of the signed-in account. The two requests of signing in are
/// anonymous; everything else takes the account from the token.
/// </summary>
[ApiController]
[Route("api/auth/passkeys")]
public class PasskeysController : AuthorizedControllerBase
{
    private readonly IPasskeyService _passkeys;

    public PasskeysController(IPasskeyService passkeys)
    {
        _passkeys = passkeys;
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("login-options")]
    public Task<IActionResult> SignInOptions() => Answer(async () => Ok(await _passkeys.SignInOptionsAsync()));

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("login")]
    public async Task<IActionResult> SignInWithPasskey(PasskeyAnswerDto dto)
    {
        try
        {
            return await Answer(async () => Ok(await _passkeys.SignInAsync(dto)));
        }
        catch (AuthException ex)
        {
            return Unauthorized(new { errors = ex.Errors });
        }
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PasskeyDto>>> List() =>
        Ok(await _passkeys.ListAsync(GetUserId()));

    /// <summary>Asks for the password, so it is limited like every other request that checks one.</summary>
    [EnableRateLimiting("auth")]
    [HttpPost("creation-options")]
    public Task<IActionResult> CreationOptions(PasskeyCreationRequestDto dto)
    {
        var userId = GetUserId();
        return Refusable(async () => Ok(await _passkeys.CreationOptionsAsync(userId, dto)));
    }

    [EnableRateLimiting("auth")]
    [HttpPost]
    public Task<IActionResult> Create(NewPasskeyDto dto)
    {
        var userId = GetUserId();
        return Refusable(async () => Ok(await _passkeys.CreateAsync(userId, dto)));
    }

    [HttpDelete("{passkeyId}")]
    public Task<IActionResult> Delete(string passkeyId)
    {
        var userId = GetUserId();
        return Refusable(async () => await _passkeys.DeleteAsync(userId, passkeyId) ? NoContent() : NotFound());
    }

    /// <summary>A refusal of a signed-in request is a 400: a 401 would end the sign-in on the phone.</summary>
    private async Task<IActionResult> Refusable(Func<Task<IActionResult>> action)
    {
        try
        {
            return await Answer(action);
        }
        catch (AuthException ex)
        {
            return BadRequest(new { errors = ex.Errors });
        }
    }

    private async Task<IActionResult> Answer(Func<Task<IActionResult>> action)
    {
        try
        {
            return await action();
        }
        catch (PasskeysNotConfiguredException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { errors = new[] { ex.Message } });
        }
    }
}
