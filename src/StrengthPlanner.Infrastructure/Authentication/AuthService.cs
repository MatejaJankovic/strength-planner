using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StrengthPlanner.Application.DTOs.Auth;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Application.Security;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Infrastructure.Identity;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.Authentication;

/// <summary>
/// Implementacija auth use-case-ova. Živi u Infrastructure jer zavisi od
/// Identity <see cref="UserManager{TUser}"/>; ugovor (IAuthService, DTO-ovi) je u Application.
/// Lozinke hešira Identity (UserManager), ne pišemo sopstveno heširanje.
/// </summary>
public class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITokenService _tokenService;
    private readonly AppDbContext _db;
    private readonly JwtSettings _jwtSettings;
    private readonly ILoginSessionService _sessions;
    private readonly TimeProvider _clock;
    private readonly IAccountMail _mail;
    private readonly AccountEraser _eraser;
    private readonly PasswordGuessLimiter _guesses;
    private readonly IClientAddress _address;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        ITokenService tokenService,
        AppDbContext db,
        IOptions<JwtSettings> jwtSettings,
        ILoginSessionService sessions,
        TimeProvider clock,
        IAccountMail mail,
        AccountEraser eraser,
        PasswordGuessLimiter guesses,
        IClientAddress address)
    {
        _userManager = userManager;
        _tokenService = tokenService;
        _db = db;
        _jwtSettings = jwtSettings.Value;
        _sessions = sessions;
        _clock = clock;
        _mail = mail;
        _eraser = eraser;
        _guesses = guesses;
        _address = address;
    }

    /// <summary>
    /// Jedina poruka koju prijava vraća pri neuspehu. Nepostojeći nalog, pogrešna lozinka i
    /// odbijena adresa moraju da izgledaju isto, inače je odgovor orakl za nabrajanje naloga.
    /// </summary>
    private const string InvalidCredentials = "Pogrešan email ili lozinka.";

    /// <summary>
    /// Jedina poruka koju registracija vraća pri neuspehu, iz istog razloga:
    /// zauzet email i uhvaćen automat ne smeju da izgledaju različito.
    ///
    /// Ranija verzija je glasila samo „Proveri podatke i pokušaj ponovo." Bila je tačna i
    /// bezbedna, ali beskorisna: korisnik koji se već registrovao tim emailom dobijao ju je
    /// posle sedam popunjenih ekrana, bez ijednog nagoveštaja šta da uradi. Prijavljeno je
    /// iz stvarne upotrebe.
    ///
    /// Nova poruka i dalje ne potvrđuje ništa — uslovna je („ako"), i identična je za sve
    /// uzroke, uključujući uhvaćenog automata. Zato i dalje nije orakl za nabrajanje naloga:
    /// isti tekst stiže i za email koji postoji i za onaj koji ne postoji. Razlika je samo
    /// u tome što čoveku daje put dalje.
    /// </summary>
    private const string RegistrationFailed =
        "Registracija nije uspela. Ako već imaš nalog sa tim emailom, prijavi se; "
        + "u suprotnom proveri podatke i pokušaj ponovo.";

    public async Task<AuthResponseDto?> RegisterAsync(RegisterDto dto)
    {
        // Zamka za automate: polje je u formularu sakriveno, pa ga čovek ne može popuniti.
        // Odgovor je isti kao za svaki drugi neuspeh, da se ne oda šta je otkrilo automat.
        if (!string.IsNullOrWhiteSpace(dto.Website))
            throw new AuthException(RegistrationFailed);

        if (await _userManager.FindByEmailAsync(dto.Email) is not null)
            return AnswerForATakenAddress(dto);

        // Profil se kreira zajedno sa nalogom (1:1, isti Guid Id preko FK-a).
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = dto.Email,
            Email = dto.Email,
            // Validacija zahteva ne propušta registraciju bez pristanka; ovde se samo beleži.
            PrivacyConsentAtUtc = _clock.GetUtcNow().UtcDateTime,
            PrivacyPolicyVersion = PrivacyPolicy.Version,
            EmailConfirmationRequestedAtUtc = _mail.Enabled ? _clock.GetUtcNow().UtcDateTime : null,
            Profile = new Profile
            {
                DisplayName = dto.DisplayName.Trim(),
                Sex = dto.Sex,
                Age = dto.Age,
                BodyweightKg = dto.BodyweightKg,
                HeightCm = dto.HeightCm,
                ExperienceLevel = dto.ExperienceLevel
            }
        };

        IdentityResult result;
        try
        {
            result = await _userManager.CreateAsync(user, dto.Password);
        }
        catch (DbUpdateException)
        {
            // Dve istovremene registracije iste adrese: obe prođu proveru, a drugu odbije tek jedinstveni
            // indeks. Dobija isti odgovor kao i svaka zauzeta adresa; sve drugo ostaje greška.
            _db.ChangeTracker.Clear();
            if (await _userManager.FindByEmailAsync(dto.Email) is null)
                throw;

            return AnswerForATakenAddress(dto);
        }

        if (!result.Succeeded)
        {
            // Dve istovremene registracije iste adrese: druga stiže dovde i mora da dobije isti odgovor.
            if (_mail.Enabled && result.Errors.All(IsTakenAddress))
                return AnswerForATakenAddress(dto);

            throw new AuthException(result.Errors.Select(e => e.Description));
        }

        if (!_mail.Enabled)
            return await SignInAsync(user);

        _mail.Queue(AccountMailKind.Confirmation, user.Email!);
        return null;
    }

    /// <summary>
    /// Kada pošta radi, registracija zauzete adrese odgovara isto kao i uspešna, a vlasnik adrese dobija
    /// poruku: tako registracija više ne otkriva koji email ima nalog. Bez pošte nema načina da se to
    /// sakrije, pa ostaje ista opšta greška kao i za svaki drugi neuspeh.
    /// </summary>
    private AuthResponseDto? AnswerForATakenAddress(RegisterDto dto)
    {
        if (!_mail.Enabled)
            throw new AuthException(RegistrationFailed);

        // Pravljenje naloga hešira lozinku, pa i ovaj put troši isto.
        BurnPasswordHashTime(dto.Password);
        _mail.Queue(AccountMailKind.AlreadyRegistered, dto.Email);
        return null;
    }

    private static bool IsTakenAddress(IdentityError error)
    {
        return error.Code is nameof(IdentityErrorDescriber.DuplicateEmail)
            or nameof(IdentityErrorDescriber.DuplicateUserName);
    }

    public async Task<AuthResponseDto> LoginAsync(LoginDto dto)
    {
        var user = await _userManager.FindByEmailAsync(dto.Email);
        if (user is null)
        {
            // Poruke su iste, ali vreme odgovora nije bilo: nepostojeći nalog se vraćao
            // odmah, a postojeći tek posle PBKDF2 heširanja. Razlika je merljiva i sama
            // po sebi odaje koji email ima nalog, pa se ovde troši isti posao uzalud.
            BurnPasswordHashTime(dto.Password);
            throw new AuthException(InvalidCredentials);
        }

        // Ista poruka kao za pogrešnu lozinku: posebna poruka o zaključavanju je
        // potvrđivala da nalog postoji svakome ko pošalje pet pogrešnih pokušaja. Zaključava se par
        // (nalog, adresa), ne ceo nalog: ko pogađa sa svoje adrese ne može da zaključa vlasnika.
        if (_guesses.IsBlocked(user.Id, _address.Value))
        {
            // I zaključan nalog troši jedno heširanje: brz odgovor bi posle pet pokušaja odao da nalog
            // postoji i ima drugu lozinku, pa i to da registracija te adrese nije uspela.
            BurnPasswordHashTime(dto.Password);
            throw new AuthException(InvalidCredentials);
        }

        if (!await _userManager.CheckPasswordAsync(user, dto.Password))
        {
            // Broji neuspešan pokušaj; posle praga se ova adresa odbija za ovaj nalog.
            _guesses.RecordFailure(user.Id, _address.Value);
            throw new AuthException(InvalidCredentials);
        }

        _guesses.Clear(user.Id, _address.Value);

        if (!user.EmailConfirmed && user.EmailConfirmationRequestedAtUtc is not null)
        {
            // Isti odgovor kao za pogrešnu lozinku. Poseban odgovor bi, uz registraciju sa izabranom
            // lozinkom, otkrivao da li je adresa pre toga bila slobodna. Ekran za prijavu zato pomoć oko
            // potvrde nudi posle svake neuspele prijave.
            if (_mail.Enabled)
                throw new AuthException(InvalidCredentials);

            // Dok pošta nije podešena niko ne bi mogao da potvrdi adresu, pa se nalog koristi bez toga. Od
            // sada se potvrda više ne traži: inače bi ga čišćenje obrisalo, sa treninzima, čim se pošta
            // vrati.
            user.EmailConfirmationRequestedAtUtc = null;
            var released = await _userManager.UpdateAsync(user);
            if (!released.Succeeded)
                throw new AuthException(released.Errors.Select(error => error.Description));
        }

        return await SignInAsync(user);
    }

    public async Task<AuthResponseDto?> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        var ticket = await _sessions.RefreshAsync(refreshToken, cancellationToken);
        if (ticket is null)
            return null;

        // Odbijena adresa se ovde namerno ne proverava: ona usporava pogađanje lozinke, a
        // kada bi gasila i postojeće prijave, ko zna tuđ email mogao bi da odjavljuje vlasnika.
        var user = await _userManager.FindByIdAsync(ticket.UserId.ToString());
        return user is null ? null : BuildResponse(user, ticket);
    }

    public Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        return _sessions.EndAsync(refreshToken, cancellationToken);
    }

    public async Task<CurrentUserDto?> GetCurrentUserAsync(Guid userId)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null)
            return null;

        // Profil ima PK = UserId.
        var profile = await _db.Profiles.AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId);

        return new CurrentUserDto
        {
            Id = user.Id,
            Email = user.Email ?? string.Empty,
            DisplayName = profile?.DisplayName,
            Sex = profile?.Sex,
            Age = profile?.Age,
            BodyweightKg = profile?.BodyweightKg,
            HeightCm = profile?.HeightCm,
            ExperienceLevel = profile?.ExperienceLevel,
            HasAvatar = profile?.AvatarBytes != null,
            PendingEmailMasked = PendingEmailMasked(user)
        };
    }

    public async Task<CurrentUserDto> UpdateProfileAsync(Guid userId, UpdateProfileDto dto)
    {
        var profile = await CreateProfileIfMissingAsync(userId);

        // Prazan unos je "nemam ime", a ne ime od nula znakova: bez ovoga bi razmak iz
        // polja postao naslov profila.
        profile.DisplayName = string.IsNullOrWhiteSpace(dto.DisplayName)
            ? null
            : dto.DisplayName.Trim();
        profile.Sex = dto.Sex;
        profile.Age = dto.Age;
        profile.BodyweightKg = dto.BodyweightKg;
        profile.HeightCm = dto.HeightCm;
        profile.ExperienceLevel = dto.ExperienceLevel;

        await _db.SaveChangesAsync();

        return await BuildCurrentUserAsync(userId, profile);
    }

    public async Task<CurrentUserDto> SetAvatarAsync(Guid userId, byte[] content)
    {
        if (content.Length == 0)
            throw new AuthException("Slika je prazna.");

        // Granica se proverava i ovde, ne samo u zahtevu: servis je ugovor za sebe, a
        // veličina je jedini razlog zbog kog ovaj upis može da naškodi bazi.
        if (content.Length > ImageFormat.MaximumSizeBytes)
            throw new AuthException(
                $"Slika je veća od {ImageFormat.MaximumSizeBytes / (1024 * 1024)} MB.");

        // Tip se čita iz bajtova. Da se verovalo zaglavlju zahteva, bilo šta poslato kao
        // "image/png" vraćalo bi se posle pregledačima pod tim tipom.
        var contentType = ImageFormat.Detect(content)
            ?? throw new AuthException($"Podržane su samo slike: {ImageFormat.SupportedFormats}.");

        // Čuva se bez podataka koje telefon upiše o snimku (mesto, vreme, uređaj).
        var cleaned = ImageMetadata.Strip(content, contentType)
            ?? throw new AuthException("Slika je oštećena i ne može da se sačuva. Izaberi drugu.");

        var profile = await RequireExistingProfileAsync(userId);

        profile.AvatarBytes = cleaned;
        profile.AvatarContentType = contentType;

        await _db.SaveChangesAsync();

        return await BuildCurrentUserAsync(userId, profile);
    }

    public async Task<AvatarDto?> GetAvatarAsync(Guid userId)
    {
        // Upit je uvek po vlasniku, kao svaki drugi u ovom servisu; bez toga bi slika bila
        // jedini podatak koji se čita bez provere čiji je.
        var avatar = await _db.Profiles.AsNoTracking()
            .Where(profile => profile.UserId == userId)
            .Select(profile => new { profile.AvatarBytes, profile.AvatarContentType })
            .FirstOrDefaultAsync();

        return avatar?.AvatarBytes is { Length: > 0 } content && avatar.AvatarContentType is { } type
            ? new AvatarDto(content, type)
            : null;
    }

    public async Task<CurrentUserDto> RemoveAvatarAsync(Guid userId)
    {
        var profile = await RequireExistingProfileAsync(userId);

        profile.AvatarBytes = null;
        profile.AvatarContentType = null;

        await _db.SaveChangesAsync();

        return await BuildCurrentUserAsync(userId, profile);
    }

    /// <summary>
    /// Profil ulogovanog korisnika, kreiran prazan ako ne postoji.
    ///
    /// Smeju da ga zovu samo pozivaoci koji odmah upisuju **sva** polja profila —
    /// praktično samo <see cref="UpdateProfileAsync"/>. Prazan profil ima
    /// <c>Age = 0</c> i <c>BodyweightKg = 0</c>, jer su ta polja u entitetu ne-nullable;
    /// ko ih ne prepiše, upisao je profil koji tvrdi da vežbač ima nula godina i nula
    /// kilograma, i ekran profila bi to i prikazao.
    /// </summary>
    private async Task<Profile> CreateProfileIfMissingAsync(Guid userId)
    {
        var profile = await _db.Profiles.FirstOrDefaultAsync(p => p.UserId == userId);

        if (profile is null)
        {
            profile = new Profile { UserId = userId };
            _db.Profiles.Add(profile);
        }

        return profile;
    }

    /// <summary>
    /// Profil ulogovanog korisnika; greška ako ga nema.
    ///
    /// Slika se ne može postaviti pre profila. Registracija profil uvek kreira, pa je
    /// njegov nedostatak neispravno stanje naloga, a ne slučaj koji treba popuniti
    /// podrazumevanim vrednostima — kreiranje ovde bi upisalo uzrast 0 i masu 0 samo zato
    /// što je korisnik izabrao sliku.
    /// </summary>
    private async Task<Profile> RequireExistingProfileAsync(Guid userId)
    {
        return await _db.Profiles.FirstOrDefaultAsync(p => p.UserId == userId)
            ?? throw new AuthException("Profil ne postoji. Sačuvaj osnovne podatke pre slike.");
    }

    private async Task<CurrentUserDto> BuildCurrentUserAsync(Guid userId, Profile profile)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new AuthException("Korisnik ne postoji.");

        return new CurrentUserDto
        {
            Id = userId,
            Email = user.Email ?? string.Empty,
            DisplayName = profile.DisplayName,
            Sex = profile.Sex,
            Age = profile.Age,
            BodyweightKg = profile.BodyweightKg,
            HeightCm = profile.HeightCm,
            ExperienceLevel = profile.ExperienceLevel,
            HasAvatar = profile.AvatarBytes != null,
            PendingEmailMasked = PendingEmailMasked(user)
        };
    }

    /// <summary>The address that waits for confirmation, half hidden; null when nothing waits or it has expired.</summary>
    private string? PendingEmailMasked(ApplicationUser user) =>
        user.PendingEmail is not null
        && user.PendingEmailRequestedAtUtc is { } asked
        && _clock.GetUtcNow().UtcDateTime - asked < AccountMailPolicy.EmailChangeLifetime
            ? EmailMasking.Mask(user.PendingEmail)
            : null;

    public async Task<AuthResponseDto> ChangePasswordAsync(Guid userId, ChangePasswordDto dto)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new AuthException("Korisnik ne postoji.");

        // Bez ovoga je promena lozinke bila orakl za pogađanje trenutne lozinke koji ne
        // troši zaključavanje: onaj ko se domogne tuđeg tokena mogao je da pogađa u
        // nedogled i tako izvuče lozinku u čistom obliku za probanje na drugim sajtovima.
        if (_guesses.IsBlocked(user.Id, _address.Value))
            throw new AuthException(InvalidCredentials);

        if (!await _userManager.CheckPasswordAsync(user, dto.CurrentPassword))
        {
            _guesses.RecordFailure(user.Id, _address.Value);
            throw new AuthException(InvalidCredentials);
        }

        _guesses.Clear(user.Id, _address.Value);

        var result = await _userManager.ChangePasswordAsync(user, dto.CurrentPassword, dto.NewPassword);
        if (!result.Succeeded)
            throw new AuthException(result.Errors.Select(e => e.Description));

        // A change of address that waits is dropped with it: its link dies with the stamp, and keeping the address
        // would show a card for a link that no longer works.
        if (user.PendingEmail is not null)
        {
            user.PendingEmail = null;
            user.PendingEmailRequestedAtUtc = null;
            await _userManager.UpdateAsync(user);
        }

        // Identity menja security stamp pri promeni lozinke, pa svi ranije izdati tokeni
        // prestaju da važe. Prijave se i brišu, da ne ostanu u tabeli do sledećeg obnavljanja.
        // Korisnik dobija novu, da ga izmena ne izbaci iz aplikacije.
        await _sessions.EndAllAsync(user.Id);
        return await SignInAsync(user);
    }

    /// <summary>Said for a wrong password on the change of address, where the sign-in's "email or password" would confuse.</summary>
    private const string WrongPasswordForChange = "Lozinka nije tačna.";

    public async Task RequestEmailChangeAsync(Guid userId, ChangeEmailDto dto)
    {
        // The proof that the new address is the lifter's is a message, so without mail there is nothing to do.
        if (!_mail.Enabled)
            throw new MailNotConfiguredException();

        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new AuthException("Korisnik ne postoji.");

        // The same guard as changing the password: the current password is asked for, and guessing it from this
        // address stops after five tries.
        if (_guesses.IsBlocked(user.Id, _address.Value))
            throw new AuthException(WrongPasswordForChange);

        if (!await _userManager.CheckPasswordAsync(user, dto.CurrentPassword))
        {
            _guesses.RecordFailure(user.Id, _address.Value);
            throw new AuthException(WrongPasswordForChange);
        }

        _guesses.Clear(user.Id, _address.Value);

        var newEmail = dto.NewEmail.Trim();
        if (string.Equals(
                _userManager.NormalizeEmail(newEmail), user.NormalizedEmail, StringComparison.Ordinal))
        {
            throw new AuthException("Nova adresa je ista kao trenutna.");
        }

        // The rules Identity applies to an address at confirmation, applied now, so an address that can never be
        // confirmed is told to the lifter instead of becoming a link that does not work. A taken address is not
        // an error here: that is the one answer that must not differ.
        await RefuseAnAddressIdentityWillNotAcceptAsync(newEmail);

        // A second request right after the first would replace the address that waits and send nothing, because
        // of the spacing between messages: the lifter would be left with no working link.
        if (user.PendingEmailRequestedAtUtc is { } asked
            && _clock.GetUtcNow().UtcDateTime - asked < AccountMailPolicy.CooldownPerAccount)
        {
            throw new AuthException(
                "Link je upravo poslat. Sačekaj nekoliko minuta pa zatraži promenu ponovo, ako ti ne stigne.");
        }

        // Whether the new address belongs to another account is not decided here and not shown anywhere: the
        // request stores, hashes and queues exactly as for a free address, and the message with the link is the
        // one that is left out (the composer does not send it to an address that has an account). What the account
        // can read afterwards (the card, the mail to the current address) is the same either way.
        user.PendingEmail = newEmail;
        user.PendingEmailRequestedAtUtc = _clock.GetUtcNow().UtcDateTime;
        var saved = await _userManager.UpdateAsync(user);
        if (!saved.Succeeded)
            throw new AuthException(saved.Errors.Select(error => error.Description));

        BurnPasswordHashTime(dto.CurrentPassword);

        // The warning first: if the day's limit leaves room for one message only, it is the one that matters.
        _mail.Queue(AccountMailKind.EmailChangeRequested, user.Id, user.Email!);
        _mail.Queue(AccountMailKind.EmailChangeConfirmation, user.Id, newEmail);
    }

    private async Task RefuseAnAddressIdentityWillNotAcceptAsync(string newEmail)
    {
        var probe = new ApplicationUser { UserName = newEmail, Email = newEmail };
        var errors = new List<string>();
        foreach (var validator in _userManager.UserValidators)
        {
            var result = await validator.ValidateAsync(_userManager, probe);
            errors.AddRange(result.Errors
                .Where(error => error.Code is not (nameof(IdentityErrorDescriber.DuplicateEmail)
                    or nameof(IdentityErrorDescriber.DuplicateUserName)))
                .Select(error => error.Description));
        }

        if (errors.Count > 0)
            throw new AuthException(errors);
    }

    public async Task CancelEmailChangeAsync(Guid userId)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new AuthException("Korisnik ne postoji.");

        if (user.PendingEmail is null)
            return;

        // The link of the cancelled change finds nothing waiting, and says the same as an expired one.
        user.PendingEmail = null;
        user.PendingEmailRequestedAtUtc = null;
        var saved = await _userManager.UpdateAsync(user);
        if (!saved.Succeeded)
            throw new AuthException(saved.Errors.Select(error => error.Description));
    }

    /// <summary>
    /// Briše nalog i sve što mu pripada. Redosled brisanja drži <see cref="AccountEraser"/>.
    /// </summary>
    public async Task DeleteAccountAsync(Guid userId, DeleteAccountDto dto)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new AuthException("Korisnik ne postoji.");

        // Potvrdna reč se proverava PRE lozinke, i to je bezbednosna odluka, ne stilska.
        //
        // Dve provere daju dve različite poruke. Da lozinka ide prva, ko se domogne tuđeg
        // tokena mogao bi da pogađa lozinku sa namerno pogrešnom rečju: „pogrešan email
        // ili lozinka" znači da pogodak nije, a poruka o potvrdnoj reči znači da jeste — a
        // nalog se pri tome ne briše. Ovako pogrešna reč ne odaje ništa o lozinci, i
        // skupo heširanje se ne troši na zahtev koji ne može da uspe.
        //
        // Poredi se ordinalno, bez obzira na velika i mala slova. Kultura ovde ne sme da
        // učestvuje: na hostu sa turskim jezikom „i" i „I" nisu isto slovo, pa bi
        // `CurrentCultureIgnoreCase` odbijao „obriši" prema „OBRIŠI" — reč se završava
        // upravo tim slovom — i nalog se ne bi mogao obrisati, uz poruku da otkuca ono što
        // je već otkucao. Kultura nigde nije zakucana (ni u Program.cs, ni u csproj-u, ni
        // u Dockerfile-u), pa je to bila stvar hosta. Ordinalno poređenje ispravno sabija
        // š i Š i ne zavisi od jezika.
        if (!string.Equals(
                dto.Confirmation.Trim(),
                AccountDeletionPolicy.ConfirmationWord,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new AuthException(
                $"Za brisanje naloga otkucaj \"{AccountDeletionPolicy.ConfirmationWord}\".");
        }

        // Ista zaštita kao pri promeni lozinke: bez nje je brisanje naloga bilo orakl za
        // pogađanje lozinke koji ne troši zaključavanje.
        if (_guesses.IsBlocked(user.Id, _address.Value))
            throw new AuthException(InvalidCredentials);

        if (!await _userManager.CheckPasswordAsync(user, dto.CurrentPassword))
        {
            _guesses.RecordFailure(user.Id, _address.Value);
            throw new AuthException(InvalidCredentials);
        }

        // Kao i u LoginAsync i ChangePasswordAsync: ispravna lozinka briše ranije neuspele
        // pokušaje. Bez ovoga dve greške u kucanju na ovom ekranu ostaju na nalogu i
        // kasnija obična greška pri prijavi ga zaključava.
        _guesses.Clear(user.Id, _address.Value);

        await _eraser.EraseAsync(user);
    }

    private static string RequireSecurityStamp(ApplicationUser user)
    {
        return string.IsNullOrEmpty(user.SecurityStamp)
            ? throw new AuthException("Nalog nema bezbednosni pečat; prijava nije moguća.")
            : user.SecurityStamp;
    }

    /// <summary>
    /// Heširanje lozinke nad praznim nalogom, samo da bi neuspela prijava trajala isto
    /// koliko i uspela. Rezultat se namerno odbacuje.
    /// </summary>
    private void BurnPasswordHashTime(string password)
    {
        _userManager.PasswordHasher.HashPassword(new ApplicationUser(), password ?? string.Empty);
    }

    /// <summary>Otvara novu prijavu za nalog koji je upravo dokazao lozinku.</summary>
    private async Task<AuthResponseDto> SignInAsync(ApplicationUser user)
    {
        var ticket = await _sessions.StartAsync(user.Id, RequireSecurityStamp(user));
        return BuildResponse(user, ticket);
    }

    private AuthResponseDto BuildResponse(ApplicationUser user, LoginSessionTicket ticket)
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
}
