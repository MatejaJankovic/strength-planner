using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using StrengthPlanner.Application.DTOs.Auth;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Infrastructure.Authentication;

namespace StrengthPlanner.API.Controllers;

/// <summary>
/// Zaboravljena lozinka i potvrda email adrese. Sve je anonimno: ko ovo koristi, još nije prijavljen.
///
/// Zahtev za poruku odgovara isto za svaku adresu i samo je predaje u red: nalog se traži tek kasnije,
/// pa ni sadržaj ni trajanje odgovora ne otkrivaju da li nalog postoji.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/auth")]
public class AccountRecoveryController : AuthorizedControllerBase
{
    internal const string RequestAccepted = "Ako za tu adresu postoji nalog, poruka stiže za nekoliko minuta.";

    private const string MailUnavailable = "Slanje poruka na ovom serveru nije podešeno.";

    private readonly IAccountRecoveryService _recovery;
    private readonly IAccountMail _mail;

    public AccountRecoveryController(IAccountRecoveryService recovery, IAccountMail mail)
    {
        _recovery = recovery;
        _mail = mail;
    }

    [HttpGet("options")]
    public ActionResult<AuthOptionsDto> Options([FromServices] IOptions<PasskeySettings> passkeys)
    {
        return new AuthOptionsDto { EmailEnabled = _mail.Enabled, PasskeysEnabled = passkeys.Value.Enabled };
    }

    [EnableRateLimiting("recovery")]
    [HttpPost("forgot-password")]
    public IActionResult ForgotPassword(EmailRequestDto dto)
    {
        return QueueMessage(AccountMailKind.PasswordReset, dto.Email);
    }

    [EnableRateLimiting("recovery")]
    [HttpPost("resend-confirmation")]
    public IActionResult ResendConfirmation(EmailRequestDto dto)
    {
        return QueueMessage(AccountMailKind.Confirmation, dto.Email);
    }

    [EnableRateLimiting("auth")]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordDto dto)
    {
        try
        {
            await _recovery.ResetPasswordAsync(dto);
            return NoContent();
        }
        catch (AuthException ex)
        {
            return BadRequest(new { errors = ex.Errors });
        }
    }

    [EnableRateLimiting("auth")]
    [HttpPost("confirm-email")]
    public async Task<IActionResult> ConfirmEmail(ConfirmEmailDto dto)
    {
        try
        {
            return Ok(new ConfirmedEmailDto { Email = await _recovery.ConfirmEmailAsync(dto) });
        }
        catch (AuthException ex)
        {
            return BadRequest(new { errors = ex.Errors });
        }
    }

    /// <summary>
    /// Changes the address with the link sent to the new one and the password of the account. Anonymous like the
    /// other links from a message: the change signs every device out, so there is no session to hold it.
    /// </summary>
    [EnableRateLimiting("auth")]
    [HttpPost("confirm-email-change")]
    public async Task<IActionResult> ConfirmEmailChange(ConfirmEmailDto dto)
    {
        try
        {
            return Ok(new ConfirmedEmailDto { Email = await _recovery.ConfirmEmailChangeAsync(dto) });
        }
        catch (AuthException ex)
        {
            return BadRequest(new { errors = ex.Errors });
        }
    }

    private IActionResult QueueMessage(AccountMailKind kind, string email)
    {
        if (!_mail.Enabled)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { errors = new[] { MailUnavailable } });
        }

        _mail.Queue(kind, email);
        return Accepted(new { message = RequestAccepted });
    }
}
