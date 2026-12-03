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
/// own text into a mail sent to it. The text and the HTML of a message are made from the same
/// <see cref="MailContent"/>, so they say the same.
/// </summary>
public class AccountMailComposer
{
    private readonly ILogger<AccountMailComposer> _logger;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AccountMailThrottle _throttle;
    private readonly MailSettings _settings;
    private readonly TimeProvider _clock;

    public AccountMailComposer(
        UserManager<ApplicationUser> userManager,
        AccountMailThrottle throttle,
        IOptions<MailSettings> settings,
        TimeProvider clock,
        ILogger<AccountMailComposer> logger)
    {
        _clock = clock;
        _logger = logger;
        _userManager = userManager;
        _throttle = throttle;
        _settings = settings.Value;
    }

    public async Task<ComposedMail?> ComposeAsync(AccountMailRequest request)
    {
        // With an account named, the address is only where the message goes (a new address that belongs to no
        // account yet, or an old one that no account has any more).
        var user = request.UserId is { } userId
            ? await _userManager.FindByIdAsync(userId.ToString())
            : await _userManager.FindByEmailAsync(request.Email);
        if (user?.Email is null)
            return null;

        var recipient = request.UserId is null ? user.Email : request.Email;

        // The link goes to the address that waits, and only while it still waits: a cancelled change, a newer
        // request for another address or an expired one has nothing to confirm. It is made from the address as
        // stored (the token is bound to it), and sent to that one.
        if (request.Kind == AccountMailKind.EmailChangeConfirmation)
        {
            if (!IsWaitingFor(user, request.Email))
                return null;

            // An address that belongs to another account gets no link. The request was answered the same as for a
            // free one; this is the only place the difference is made, and it shows to nobody who asked.
            var holder = await _userManager.FindByEmailAsync(user.PendingEmail!);
            if (holder is not null && holder.Id != user.Id)
                return null;

            recipient = user.PendingEmail!;
        }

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

        var content = request.Kind switch
        {
            AccountMailKind.AlreadyRegistered when awaiting => new MailContent(
                "Nalog čeka potvrdu",
                "Nalog sa ovom adresom već postoji i čeka potvrdu.",
                new MailBlock[]
                {
                    new MailParagraph(
                        $"Neko je pokušao da napravi nalog u aplikaciji {MailBranding.AppName} sa ovom adresom, a nalog "
                        + "već postoji i čeka potvrdu. Novi nalog nije napravljen."),
                    new MailParagraph(
                        "Potvrdi ga lozinkom izabranom pri prvoj registraciji, u roku od "
                        + $"{Hours(AccountMailPolicy.ConfirmationLifetime)}:"),
                    new MailAction(
                        "Potvrdi adresu",
                        Link("confirm-email", user, await _userManager.GenerateEmailConfirmationTokenAsync(user))),
                    new MailParagraph("Ako tu lozinku ne znaš, postavi novu:"),
                    new MailAction("Postavi novu lozinku", $"{BaseUrl}/forgot-password", Primary: false),
                    new MailParagraph("Ako nalog nije tvoj, zanemari poruku.")
                }),

            AccountMailKind.PasswordReset => new MailContent(
                "Nova lozinka",
                $"Link za novu lozinku važi {Hours(AccountMailPolicy.PasswordResetLifetime)}.",
                new MailBlock[]
                {
                    new MailParagraph($"Za ovu adresu je zatražena nova lozinka u aplikaciji {MailBranding.AppName}."),
                    new MailParagraph($"Postavi novu lozinku u roku od {Hours(AccountMailPolicy.PasswordResetLifetime)}:"),
                    new MailAction(
                        "Postavi novu lozinku",
                        Link("reset-password", user, await _userManager.GeneratePasswordResetTokenAsync(user))),
                    new MailParagraph("Ako zahtev nije od tebe, zanemari poruku. Lozinka ostaje ista.")
                }),

            AccountMailKind.Confirmation => new MailContent(
                "Potvrdi email adresu",
                "Potvrdi adresu da bi nalog mogao da se koristi.",
                new MailBlock[]
                {
                    new MailParagraph($"Za ovu adresu je napravljen nalog u aplikaciji {MailBranding.AppName}."),
                    new MailParagraph(
                        "Potvrdi adresu i upiši lozinku koju imaš za nalog, u roku od "
                        + $"{Hours(AccountMailPolicy.ConfirmationLifetime)}:"),
                    new MailAction(
                        "Potvrdi adresu",
                        Link("confirm-email", user, await _userManager.GenerateEmailConfirmationTokenAsync(user))),
                    new MailParagraph(
                        "Ako nalog nije tvoj, zanemari poruku. Nalog koji se ne potvrdi briše se "
                        + $"{AccountMailPolicy.UnconfirmedAccountLifetime.Days} dana posle registracije.")
                }),

            AccountMailKind.AlreadyRegistered => new MailContent(
                "Nalog već postoji",
                "Novi nalog nije napravljen i ništa nije promenjeno.",
                new MailBlock[]
                {
                    new MailParagraph(
                        $"Neko je pokušao da napravi nalog u aplikaciji {MailBranding.AppName} sa ovom adresom, a nalog "
                        + "već postoji. Novi nalog nije napravljen i ništa nije promenjeno."),
                    new MailParagraph("Ako je pokušaj tvoj, prijavi se ili postavi novu lozinku:"),
                    new MailAction("Postavi novu lozinku", $"{BaseUrl}/forgot-password"),
                    new MailParagraph("Ako nije, zanemari poruku.")
                }),

            AccountMailKind.PasswordChanged => new MailContent(
                "Lozinka je promenjena",
                "Lozinka tvog naloga je promenjena i svi uređaji su odjavljeni.",
                new MailBlock[]
                {
                    new MailParagraph(
                        $"Lozinka tvog naloga u aplikaciji {MailBranding.AppName} upravo je promenjena preko linka iz poruke, "
                        + "i svi uređaji su odjavljeni. Prijave otiskom ili licem, ako si ih dodao, obrisane su."),
                    new MailParagraph("Ako to nije bio tvoj zahtev, odmah postavi novu lozinku:"),
                    new MailAction("Postavi novu lozinku", $"{BaseUrl}/forgot-password"),
                    new MailParagraph("Proveri i ko ima pristup tvojoj pošti.")
                }),

            AccountMailKind.EmailChangeConfirmation => new MailContent(
                "Potvrdi novu email adresu",
                "Potvrdi adresu da bi postala adresa naloga.",
                new MailBlock[]
                {
                    new MailParagraph(
                        $"Zatražena je promena email adrese naloga u aplikaciji {MailBranding.AppName} na ovu adresu."),
                    new MailParagraph(
                        "Potvrdi promenu i upiši lozinku naloga, u roku od "
                        + $"{Hours(AccountMailPolicy.EmailChangeLifetime)}:"),
                    new MailAction(
                        "Potvrdi novu adresu",
                        Link(
                            "confirm-email-change",
                            user,
                            await _userManager.GenerateChangeEmailTokenAsync(user, user.PendingEmail!))),
                    new MailParagraph("Ako zahtev nije tvoj, zanemari poruku. Adresa naloga ostaje ista.")
                }),

            AccountMailKind.EmailChangeRequested => new MailContent(
                "Zatražena je promena email adrese",
                "Ako to nisi bio ti, odmah promeni lozinku.",
                new MailBlock[]
                {
                    new MailParagraph(
                        $"U aplikaciji {MailBranding.AppName} zatražena je promena email adrese tvog naloga. "
                        + "Promena važi tek kada se potvrdi linkom koji je poslat na novu adresu, uz lozinku naloga."),
                    new MailParagraph("Ako si to bio ti, ne treba ništa više. Ako nisi, odmah postavi novu lozinku:"),
                    new MailAction("Postavi novu lozinku", $"{BaseUrl}/forgot-password"),
                    new MailParagraph("Nova lozinka poništava i link za promenu adrese.")
                }),

            AccountMailKind.EmailChanged => new MailContent(
                "Email adresa naloga je promenjena",
                "Ova adresa više nije adresa naloga i svi uređaji su odjavljeni.",
                new MailBlock[]
                {
                    new MailParagraph(
                        $"Email adresa tvog naloga u aplikaciji {MailBranding.AppName} upravo je promenjena i svi "
                        + "uređaji su odjavljeni. Ova adresa više nije adresa naloga."),
                    new MailParagraph(
                        "Ako to nisi bio ti, javi se na kontakt adresu iz politike privatnosti, sa ove adrese:"),
                    new MailAction("Politika privatnosti", $"{BaseUrl}/privacy")
                }),

            _ => null
        };

        var mail = content is null
            ? null
            : new OutgoingMail(recipient, content.Subject, MailRenderer.Plain(content), MailRenderer.Html(content));

        return mail is null ? null : new ComposedMail(mail, ticket);
    }

    private bool IsWaitingFor(ApplicationUser user, string address) =>
        user.PendingEmail is not null
        && string.Equals(user.PendingEmail, address, StringComparison.OrdinalIgnoreCase)
        && user.PendingEmailRequestedAtUtc is { } asked
        && _clock.GetUtcNow().UtcDateTime - asked < AccountMailPolicy.EmailChangeLifetime;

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
}
