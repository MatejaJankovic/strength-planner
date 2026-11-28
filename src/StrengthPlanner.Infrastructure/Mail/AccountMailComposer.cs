using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Application.Security;
using StrengthPlanner.Infrastructure.Identity;

namespace StrengthPlanner.Infrastructure.Mail;

/// <summary>A message ready to go, and the count it holds against the limits.</summary>
public record ComposedMail(OutgoingMail Mail, MailTicket? Ticket);

/// <summary>
/// Turns a request into a message, or into nothing when there is nothing to send: no account, an address
/// already confirmed, or too many messages lately. The token is made here, right before sending, and the
/// message goes to the address stored on the account, never to the one that was typed.
///
/// A message carries no name the lifter chose: whoever registers an address could otherwise put their
/// own text into a mail sent to it.
/// </summary>
public class AccountMailComposer
{
    private readonly ILogger<AccountMailComposer> _logger;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AccountMailThrottle _throttle;
    private readonly MailSettings _settings;

    public AccountMailComposer(
        UserManager<ApplicationUser> userManager,
        AccountMailThrottle throttle,
        IOptions<MailSettings> settings,
        ILogger<AccountMailComposer> logger)
    {
        _logger = logger;
        _userManager = userManager;
        _throttle = throttle;
        _settings = settings.Value;
    }

    public async Task<ComposedMail?> ComposeAsync(AccountMailRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user?.Email is null)
            return null;

        // Potvrđena adresa, i nalog od kog se potvrda ne traži, nemaju šta da potvrde.
        if (request.Kind == AccountMailKind.Confirmation
            && (user.EmailConfirmed || user.EmailConfirmationRequestedAtUtc is null))
        {
            return null;
        }

        var permit = _throttle.TryAcquire(user.Id, request.Kind, out var ticket);
        if (permit != MailPermit.Granted)
        {
            // Bez adrese: zapis treba onome ko održava server, da vidi zašto poruke ne stižu.
            _logger.Log(
                permit == MailPermit.DailyLimit ? LogLevel.Warning : LogLevel.Information,
                "A {Kind} message was not sent because of the sending limits ({Limit}).", request.Kind, permit);
            return null;
        }

        // Ponovljena registracija naloga koji čeka potvrdu: vlasniku adrese treba nov link, a ne uputstvo
        // da se prijavi, što još ne može.
        var awaiting = !user.EmailConfirmed && user.EmailConfirmationRequestedAtUtc is not null;

        var mail = request.Kind switch
        {
            AccountMailKind.AlreadyRegistered when awaiting => new OutgoingMail(
                user.Email,
                "Nalog čeka potvrdu",
                Text(
                    "Neko je pokušao da napravi nalog u aplikaciji Strength Planner sa ovom adresom, a nalog već "
                    + "postoji i čeka potvrdu. Novi nalog nije napravljen.",
                    "Potvrdi ga ovim linkom i lozinkom izabranom pri prvoj registraciji (link važi najviše "
                    + $"{Hours(AccountMailPolicy.ConfirmationLifetime)}):",
                    Link("confirm-email", user, await _userManager.GenerateEmailConfirmationTokenAsync(user)),
                    "Ako tu lozinku ne znaš, postavi novu:",
                    $"{BaseUrl}/forgot-password",
                    "Ako nalog nije tvoj, zanemari poruku.")),

            AccountMailKind.PasswordReset => new OutgoingMail(
                user.Email,
                "Nova lozinka",
                Text(
                    "Za ovu adresu je zatražena nova lozinka u aplikaciji Strength Planner.",
                    $"Postavi je na ovom linku (važi {Hours(AccountMailPolicy.PasswordResetLifetime)}):",
                    Link("reset-password", user, await _userManager.GeneratePasswordResetTokenAsync(user)),
                    "Ako zahtev nije od tebe, zanemari poruku. Lozinka ostaje ista.")),

            AccountMailKind.Confirmation => new OutgoingMail(
                user.Email,
                "Potvrdi email adresu",
                Text(
                    "Za ovu adresu je napravljen nalog u aplikaciji Strength Planner.",
                    "Potvrdi adresu na ovom linku i upiši lozinku koju imaš za nalog (link važi najviše "
                    + $"{Hours(AccountMailPolicy.ConfirmationLifetime)}):",
                    Link("confirm-email", user, await _userManager.GenerateEmailConfirmationTokenAsync(user)),
                    "Ako nalog nije tvoj, zanemari poruku. Nalog koji se ne potvrdi briše se "
                    + $"{AccountMailPolicy.UnconfirmedAccountLifetime.Days} dana posle registracije.")),

            AccountMailKind.AlreadyRegistered => new OutgoingMail(
                user.Email,
                "Nalog već postoji",
                Text(
                    "Neko je pokušao da napravi nalog u aplikaciji Strength Planner sa ovom adresom, a nalog "
                    + "već postoji. Novi nalog nije napravljen i ništa nije promenjeno.",
                    "Ako je pokušaj tvoj, prijavi se ili postavi novu lozinku:",
                    $"{BaseUrl}/forgot-password",
                    "Ako nije, zanemari poruku.")),

            AccountMailKind.PasswordChanged => new OutgoingMail(
                user.Email,
                "Lozinka je promenjena",
                Text(
                    "Lozinka tvog naloga u aplikaciji Strength Planner upravo je promenjena preko linka iz poruke, "
                    + "i svi uređaji su odjavljeni.",
                    "Ako to nije bio tvoj zahtev, odmah postavi novu lozinku:",
                    $"{BaseUrl}/forgot-password",
                    "Proveri i ko ima pristup tvojoj pošti.")),

            _ => null
        };

        return mail is null ? null : new ComposedMail(mail, ticket);
    }

    private string BaseUrl => _settings.LinkBaseUrl!.TrimEnd('/');

    // Token ide iza znaka #: taj deo adrese pregledač ne šalje serveru, pa ne završi u zapisima.
    private string Link(string page, ApplicationUser user, string token)
    {
        return $"{BaseUrl}/{page}#uid={user.Id:N}&token={WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token))}";
    }

    private static string Hours(TimeSpan lifetime)
    {
        var hours = (int)lifetime.TotalHours;
        return hours switch { 1 => "1 sat", 24 => "24 sata", _ => $"{hours} sati" };
    }

    private static string Text(params string[] paragraphs) => "Zdravo,\n\n" + string.Join("\n\n", paragraphs) + "\n";
}
