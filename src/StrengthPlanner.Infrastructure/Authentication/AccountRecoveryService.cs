using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.WebUtilities;
using StrengthPlanner.Application.DTOs.Auth;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Infrastructure.Identity;

namespace StrengthPlanner.Infrastructure.Authentication;

public class AccountRecoveryService : IAccountRecoveryService
{
    /// <summary>
    /// Jedina poruka za neispravan link, iz svih razloga: nepoznat nalog, istekao, već iskorišćen ili
    /// oštećen link ne smeju da se razlikuju.
    /// </summary>
    internal const string InvalidLink = "Link nije ispravan ili je istekao. Zatraži novu poruku.";

    private const string AddressTaken = "Ova adresa više nije slobodna.";

    private const string WrongPassword =
        "Lozinka nije tačna. Ako je ne znaš, postavi novu preko ekrana za prijavu. Ako ovaj nalog nije "
        + "tvoj, zanemari poruku.";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILoginSessionService _sessions;
    private readonly IAccountMail _mail;
    private readonly PasswordGuessLimiter _guesses;
    private readonly IClientAddress _address;

    public AccountRecoveryService(
        UserManager<ApplicationUser> userManager,
        ILoginSessionService sessions,
        IAccountMail mail,
        PasswordGuessLimiter guesses,
        IClientAddress address)
    {
        _userManager = userManager;
        _sessions = sessions;
        _mail = mail;
        _guesses = guesses;
        _address = address;
    }

    public async Task ResetPasswordAsync(ResetPasswordDto dto)
    {
        var (user, token) = await ReadLinkAsync(dto);

        // Zaključavanje se ne proverava: inače bi pet tuđih pogrešnih pokušaja sprečilo vlasnika da se
        // oporavi. Neispravan token se ne broji kao neuspela prijava.
        var result = await _userManager.ResetPasswordAsync(user, token, dto.NewPassword);
        if (!result.Succeeded)
        {
            var linkRefused = result.Errors.Any(error =>
                error.Code is nameof(IdentityErrorDescriber.InvalidToken)
                    or nameof(IdentityErrorDescriber.ConcurrencyFailure));

            throw new AuthException(linkRefused
                ? new[] { InvalidLink }
                : result.Errors.Select(error => error.Description));
        }

        // Link je stigao poštom, pa dokazuje i da adresa pripada ovome ko ga koristi.
        if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            Ensure(await _userManager.UpdateAsync(user));
        }

        // Novu lozinku postavlja onaj ko ima link iz pošte, pa se brojanje pogrešnih lozinki briše za sve adrese.
        _guesses.ClearAccount(user.Id);

        // Promena lozinke menja bezbednosni pečat, pa stari tokeni više ne važe; prijave se i brišu.
        await _sessions.EndAllAsync(user.Id);
        _mail.Queue(AccountMailKind.PasswordChanged, user.Email!);
    }

    public async Task<string> ConfirmEmailAsync(ConfirmEmailDto dto)
    {
        var (user, token) = await ReadLinkAsync(dto);

        // Prvo link: bez ispravnog tokena ovaj put ne sme da služi za proveravanje lozinki.
        var linkIsValid = await _userManager.VerifyUserTokenAsync(
            user,
            _userManager.Options.Tokens.EmailConfirmationTokenProvider,
            UserManager<ApplicationUser>.ConfirmEmailTokenPurpose,
            token);
        if (!linkIsValid)
            throw new AuthException(InvalidLink);

        // Ista zaštita od pogađanja kao na prijavi, i isti odgovor za zaključan nalog.
        if (_guesses.IsBlocked(user.Id, _address.Value))
            throw new AuthException(WrongPassword);

        if (!await _userManager.CheckPasswordAsync(user, dto.Password))
        {
            _guesses.RecordFailure(user.Id, _address.Value);
            throw new AuthException(WrongPassword);
        }

        _guesses.Clear(user.Id, _address.Value);

        // Potvrda ne menja pečat, pa isti link radi i drugi put: dupli dodir nije greška.
        var result = await _userManager.ConfirmEmailAsync(user, token);
        if (!result.Succeeded)
            throw new AuthException(InvalidLink);

        return user.Email!;
    }

    public async Task<string> ConfirmEmailChangeAsync(ConfirmEmailDto dto)
    {
        var (user, token) = await ReadLinkAsync(dto);

        // Nothing waits (never asked, cancelled, replaced or already done): the same answer as for a link that
        // has expired. The token below is bound to the address that waits, so a link for an earlier request
        // fails the same way.
        var pending = user.PendingEmail;
        if (string.IsNullOrEmpty(pending))
            throw new AuthException(InvalidLink);

        // The link first, then the password: guessing the password here needs a link that is valid.
        var linkIsValid = await _userManager.VerifyUserTokenAsync(
            user,
            _userManager.Options.Tokens.ChangeEmailTokenProvider,
            $"ChangeEmail:{pending}",
            token);
        if (!linkIsValid)
            throw new AuthException(InvalidLink);

        if (_guesses.IsBlocked(user.Id, _address.Value))
            throw new AuthException(WrongPassword);

        if (!await _userManager.CheckPasswordAsync(user, dto.Password))
        {
            _guesses.RecordFailure(user.Id, _address.Value);
            throw new AuthException(WrongPassword);
        }

        _guesses.Clear(user.Id, _address.Value);

        var oldAddress = user.Email!;

        // The user name is the address, and both are saved together by the one update the change makes, so
        // an address taken in the meantime fails it whole.
        user.UserName = pending;
        user.PendingEmail = null;
        user.PendingEmailRequestedAtUtc = null;

        IdentityResult result;
        try
        {
            result = await _userManager.ChangeEmailAsync(user, pending, token);
        }
        catch (DbUpdateException)
        {
            // Two accounts confirming the same address at the same time: the unique index refuses the second.
            throw new AuthException(AddressTaken);
        }

        if (!result.Succeeded)
        {
            var taken = result.Errors.Any(error =>
                error.Code is nameof(IdentityErrorDescriber.DuplicateEmail)
                    or nameof(IdentityErrorDescriber.DuplicateUserName));
            throw new AuthException(taken ? AddressTaken : InvalidLink);
        }

        // The change moves the security stamp, so every access token stops at once; the sessions are removed so
        // that they do not wait in the table, and the account signs in again with the new address.
        await _sessions.EndAllAsync(user.Id);
        _guesses.ClearAccount(user.Id);

        // The old address learns of it after the fact, and cannot sign in any more.
        _mail.Queue(AccountMailKind.EmailChanged, user.Id, oldAddress);

        return user.Email!;
    }

    private async Task<(ApplicationUser User, string Token)> ReadLinkAsync(MailLinkDto dto)
    {
        string token;
        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(dto.Token));
        }
        catch (FormatException)
        {
            throw new AuthException(InvalidLink);
        }

        if (!Guid.TryParse(dto.UserId, out var userId))
            throw new AuthException(InvalidLink);

        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new AuthException(InvalidLink);

        return (user, token);
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new AuthException(result.Errors.Select(error => error.Description));
    }
}
