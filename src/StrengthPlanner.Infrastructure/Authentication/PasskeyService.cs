using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StrengthPlanner.Application.DTOs.Auth;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Application.Security;
using StrengthPlanner.Infrastructure.Identity;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.Authentication;

/// <summary>
/// Sign-in with a passkey: a key pair the lifter's device holds and unlocks with a fingerprint or a face. The
/// server keeps only the public key. The WebAuthn checks are Identity's handler; this keeps the challenge on the
/// server, ties it to one use and one account, and ends in the same sign-in as a password does.
///
/// Identity's <c>SignInManager</c> is not used: it keeps the challenge in a cookie, and this API has none.
/// </summary>
public class PasskeyService : IPasskeyService
{
    /// <summary>The one answer to a sign-in that did not work, whatever the reason.</summary>
    internal const string SignInRefused = "Prijava otiskom nije uspela. Prijavi se lozinkom.";

    internal const string WrongPassword = "Lozinka nije tačna.";

    internal const string RequestExpired = "Zahtev je istekao. Pokušaj ponovo.";

    internal const string NotAdded = "Uređaj nije dodat. Pokušaj ponovo.";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IPasskeyHandler<ApplicationUser> _handler;
    private readonly PasskeyChallengeStore _challenges;
    private readonly IHttpContextAccessor _http;
    private readonly PasskeySettings _settings;
    private readonly AppDbContext _db;
    private readonly PasswordGuessLimiter _guesses;
    private readonly IClientAddress _address;
    private readonly AccountSignIn _signIn;

    public PasskeyService(
        UserManager<ApplicationUser> userManager,
        IPasskeyHandler<ApplicationUser> handler,
        PasskeyChallengeStore challenges,
        IHttpContextAccessor http,
        IOptions<PasskeySettings> settings,
        AppDbContext db,
        PasswordGuessLimiter guesses,
        IClientAddress address,
        ITokenService tokenService,
        IOptions<JwtSettings> jwtSettings,
        ILoginSessionService sessions,
        IAccountMail mail)
    {
        _userManager = userManager;
        _handler = handler;
        _challenges = challenges;
        _http = http;
        _settings = settings.Value;
        _db = db;
        _guesses = guesses;
        _address = address;
        _signIn = new AccountSignIn(userManager, tokenService, jwtSettings.Value, sessions, mail);
    }

    public bool Enabled => _settings.Enabled;

    private HttpContext Context =>
        _http.HttpContext ?? throw new InvalidOperationException("Passkeys are only handled within a request.");

    public async Task<PasskeyOptionsDto> SignInOptionsAsync()
    {
        EnsureEnabled();

        // No account is named: the device offers the passkeys it holds for this site, and nothing here can be used
        // to ask whether an address has an account.
        var options = await _handler.MakeRequestOptionsAsync(null!, Context);
        return new PasskeyOptionsDto
        {
            RequestId = _challenges.AddSignIn(options.AssertionState!, _address.Value),
            OptionsJson = options.RequestOptionsJson
        };
    }

    public async Task<AuthResponseDto> SignInAsync(PasskeyAnswerDto dto)
    {
        EnsureEnabled();
        var challenge = _challenges.TakeSignIn(dto.RequestId) ?? throw new AuthException(SignInRefused);

        PasskeyAssertionResult<ApplicationUser> result;
        try
        {
            result = await _handler.PerformAssertionAsync(new PasskeyAssertionContext
            {
                HttpContext = Context,
                CredentialJson = dto.CredentialJson,
                AssertionState = challenge.State
            });
        }
        catch (Exception unreadable) when (IsUnreadable(unreadable))
        {
            throw new AuthException(SignInRefused);
        }

        if (!result.Succeeded)
            throw new AuthException(SignInRefused);

        var userId = result.User.Id;
        var stamp = result.User.SecurityStamp;

        // Under the account lock, and read again: a password reset removes every passkey, and storing the one just
        // used (its counter) would otherwise put a removed one back.
        await using var transaction = await _db.Database.BeginTransactionAsync();
        await AccountTrainingLock.AcquireAsync(_db, userId, CancellationToken.None);
        _db.ChangeTracker.Clear();

        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null
            || user.SecurityStamp != stamp
            || await _userManager.GetPasskeyAsync(user, result.Passkey.CredentialId) is null
            || !await _signIn.PassesEmailGateAsync(user))
        {
            throw new AuthException(SignInRefused);
        }

        var saved = await _userManager.AddOrUpdatePasskeyAsync(user, result.Passkey);
        if (!saved.Succeeded)
            throw new AuthException(SignInRefused);

        var response = await _signIn.StartAsync(user);
        await transaction.CommitAsync();
        return response;
    }

    public async Task<IReadOnlyList<PasskeyDto>> ListAsync(Guid userId)
    {
        var user = await RequireUserAsync(userId);
        var passkeys = await _userManager.GetPasskeysAsync(user);
        return passkeys.OrderBy(passkey => passkey.CreatedAt).Select(ToDto).ToList();
    }

    public async Task<PasskeyOptionsDto> CreationOptionsAsync(Guid userId, PasskeyCreationRequestDto dto)
    {
        EnsureEnabled();
        var user = await RequireUserAsync(userId);

        // The same guard as changing the password: guessing it from this address stops after five tries.
        if (_guesses.IsBlocked(user.Id, _address.Value))
            throw new AuthException(WrongPassword);

        if (!await _userManager.CheckPasswordAsync(user, dto.CurrentPassword))
        {
            _guesses.RecordFailure(user.Id, _address.Value);
            throw new AuthException(WrongPassword);
        }

        _guesses.Clear(user.Id, _address.Value);
        await EnsureRoomAsync(user);

        var name = await _db.Profiles
            .Where(profile => profile.UserId == userId)
            .Select(profile => profile.DisplayName)
            .FirstOrDefaultAsync();
        var email = user.Email ?? string.Empty;

        var options = await _handler.MakeCreationOptionsAsync(
            new PasskeyUserEntity
            {
                Id = user.Id.ToString(),
                Name = email,
                DisplayName = string.IsNullOrWhiteSpace(name) ? email : name.Trim()
            },
            Context);

        return new PasskeyOptionsDto
        {
            RequestId = _challenges.AddRegistration(options.AttestationState!, user.Id, user.SecurityStamp!),
            OptionsJson = options.CreationOptionsJson
        };
    }

    public async Task<PasskeyDto> CreateAsync(Guid userId, NewPasskeyDto dto)
    {
        EnsureEnabled();
        var challenge = _challenges.TakeRegistration(dto.RequestId);
        if (challenge is null || challenge.UserId != userId)
            throw new AuthException(RequestExpired);

        PasskeyAttestationResult result;
        try
        {
            result = await _handler.PerformAttestationAsync(new PasskeyAttestationContext
            {
                HttpContext = Context,
                CredentialJson = dto.CredentialJson,
                AttestationState = challenge.State
            });
        }
        catch (Exception unreadable) when (IsUnreadable(unreadable))
        {
            throw new AuthException(NotAdded);
        }

        // The handler does not know who is signed in; the account the challenge was made for has to be the caller.
        if (!result.Succeeded || result.UserEntity.Id != userId.ToString())
            throw new AuthException(NotAdded);

        await using var transaction = await _db.Database.BeginTransactionAsync();
        await AccountTrainingLock.AcquireAsync(_db, userId, CancellationToken.None);
        _db.ChangeTracker.Clear();

        var user = await RequireUserAsync(userId);
        if (user.SecurityStamp != challenge.SecurityStamp)
            throw new AuthException(RequestExpired);

        await EnsureRoomAsync(user);

        var passkey = result.Passkey;
        passkey.Name = string.IsNullOrWhiteSpace(dto.Name) ? PasskeyPolicy.DefaultName : dto.Name.Trim();
        var saved = await _userManager.AddOrUpdatePasskeyAsync(user, passkey);
        if (!saved.Succeeded)
            throw new AuthException(NotAdded);

        await transaction.CommitAsync();
        return ToDto(passkey);
    }

    public async Task<bool> DeleteAsync(Guid userId, string passkeyId)
    {
        byte[] credentialId;
        try
        {
            credentialId = WebEncoders.Base64UrlDecode(passkeyId);
        }
        catch (FormatException)
        {
            return false;
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        await AccountTrainingLock.AcquireAsync(_db, userId, CancellationToken.None);
        // The check of the access token read the account into this context before the lock; a sign-in or another
        // removal since then would make saving that copy fail.
        _db.ChangeTracker.Clear();

        var user = await RequireUserAsync(userId);
        if (await _userManager.GetPasskeyAsync(user, credentialId) is null)
            return false;

        var removed = await _userManager.RemovePasskeyAsync(user, credentialId);
        if (!removed.Succeeded)
            throw new AuthException(removed.Errors.Select(error => error.Description));

        await transaction.CommitAsync();
        return true;
    }

    private void EnsureEnabled()
    {
        if (!Enabled)
            throw new PasskeysNotConfiguredException();
    }

    private async Task<ApplicationUser> RequireUserAsync(Guid userId) =>
        await _userManager.FindByIdAsync(userId.ToString()) ?? throw new AuthException("Korisnik ne postoji.");

    private async Task EnsureRoomAsync(ApplicationUser user)
    {
        if ((await _userManager.GetPasskeysAsync(user)).Count >= PasskeyPolicy.MaxPerAccount)
        {
            throw new AuthException(
                $"Dodato je najviše uređaja ({PasskeyPolicy.MaxPerAccount}). Obriši neki pa dodaj novi.");
        }
    }

    /// <summary>What the handler throws, instead of refusing, for an answer it cannot read at all.</summary>
    private static bool IsUnreadable(Exception exception) =>
        exception is JsonException or FormatException or ArgumentException or InvalidOperationException;

    private static PasskeyDto ToDto(UserPasskeyInfo passkey) => new()
    {
        Id = WebEncoders.Base64UrlEncode(passkey.CredentialId),
        Name = passkey.Name ?? PasskeyPolicy.DefaultName,
        CreatedAt = passkey.CreatedAt
    };
}
