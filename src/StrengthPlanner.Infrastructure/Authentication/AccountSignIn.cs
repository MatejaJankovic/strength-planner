using Microsoft.AspNetCore.Identity;
using StrengthPlanner.Application.DTOs.Auth;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Infrastructure.Identity;

namespace StrengthPlanner.Infrastructure.Authentication;

/// <summary>
/// What happens once an account has proved itself, by password or by passkey: the rule about an unconfirmed
/// address, and a new sign-in with its tokens. In one place, so one way of signing in cannot skip what the other
/// asks.
/// </summary>
internal sealed class AccountSignIn
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITokenService _tokenService;
    private readonly JwtSettings _jwtSettings;
    private readonly ILoginSessionService _sessions;
    private readonly IAccountMail _mail;

    public AccountSignIn(
        UserManager<ApplicationUser> userManager,
        ITokenService tokenService,
        JwtSettings jwtSettings,
        ILoginSessionService sessions,
        IAccountMail mail)
    {
        _userManager = userManager;
        _tokenService = tokenService;
        _jwtSettings = jwtSettings;
        _sessions = sessions;
        _mail = mail;
    }

    /// <summary>
    /// False when the account waits for its address to be confirmed and the server can send mail: it does not
    /// sign in yet. A server without mail lets it in and stops asking.
    /// </summary>
    public async Task<bool> PassesEmailGateAsync(ApplicationUser user)
    {
        if (user.EmailConfirmed || user.EmailConfirmationRequestedAtUtc is null)
            return true;

        if (_mail.Enabled)
            return false;

        // Dok pošta nije podešena niko ne bi mogao da potvrdi adresu, pa se nalog koristi bez toga. Od
        // sada se potvrda više ne traži: inače bi ga čišćenje obrisalo, sa treninzima, čim se pošta
        // vrati.
        user.EmailConfirmationRequestedAtUtc = null;
        var released = await _userManager.UpdateAsync(user);
        if (!released.Succeeded)
            throw new AuthException(released.Errors.Select(error => error.Description));

        return true;
    }

    /// <summary>Otvara novu prijavu za nalog koji se upravo dokazao.</summary>
    public async Task<AuthResponseDto> StartAsync(ApplicationUser user)
    {
        var ticket = await _sessions.StartAsync(user.Id, RequireSecurityStamp(user));
        return Respond(user, ticket);
    }

    public AuthResponseDto Respond(ApplicationUser user, LoginSessionTicket ticket)
    {
        var email = user.Email ?? string.Empty;
        return new AuthResponseDto
        {
            UserId = user.Id,
            Email = email,
            // Prazan stamp bi značio token koji prolazi prijavu a pada na svakom
            // narednom zahtevu — bolje odmah pasti, uz jasan razlog.
            Token = _tokenService.CreateToken(user.Id, email, RequireSecurityStamp(user), ticket.SessionId),
            ExpiresAt = DateTime.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes),
            RefreshToken = ticket.RefreshToken
        };
    }

    private static string RequireSecurityStamp(ApplicationUser user)
    {
        return string.IsNullOrEmpty(user.SecurityStamp)
            ? throw new AuthException("Nalog nema bezbednosni pečat; prijava nije moguća.")
            : user.SecurityStamp;
    }
}
