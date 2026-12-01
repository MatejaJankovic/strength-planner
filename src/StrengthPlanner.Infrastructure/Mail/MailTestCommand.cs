using MailKit.Net.Smtp;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using MimeKit;
using StrengthPlanner.Application.Interfaces;

namespace StrengthPlanner.Infrastructure.Mail;

/// <summary>
/// <c>send-test-mail &lt;address&gt;</c>: sends one message with the settings the app would use and says what
/// the mail server answered, then exits. It starts no web server and touches no database. Without it the
/// only way to try the settings is to register an account, and a refusal is then only a line in the log.
///
/// The whole text of an error goes to the console of whoever runs the command, who typed the address; the
/// logs of the running app never carry it.
/// </summary>
public static class MailTestCommand
{
    public const string Name = "send-test-mail";

    public const int Sent = 0;
    public const int NotSent = 1;
    public const int WrongUsage = 2;

    public static bool Matches(IReadOnlyList<string> arguments) => arguments.Count > 0 && arguments[0] == Name;

    public static async Task<int> RunAsync(
        IReadOnlyList<string> arguments,
        IConfiguration configuration,
        bool isDevelopment,
        TextWriter output,
        CancellationToken cancellationToken = default)
    {
        if (arguments.Count != 2
            || !MailboxAddress.TryParse(arguments[1], out var recipient)
            || !recipient.Address.Contains('@'))
        {
            await output.WriteLineAsync($"Upotreba: {Name} <email adresa>");
            return WrongUsage;
        }

        MailSettings settings;
        MailDelivery delivery;
        try
        {
            settings = configuration.GetSection(MailSettings.SectionName).Get<MailSettings>() ?? new MailSettings();
            delivery = settings.Validate(isDevelopment);
        }
        catch (InvalidOperationException exception)
        {
            await output.WriteLineAsync($"Podešavanja pošte nisu ispravna: {exception.Message}");
            return NotSent;
        }

        await output.WriteLineAsync(settings.Describe());
        if (delivery == MailDelivery.Disabled)
            return NotSent;

        var options = Options.Create(settings);
        IMailSender sender = delivery == MailDelivery.PickupDirectory
            ? new PickupDirectoryMailSender(options)
            : new SmtpMailSender(options);

        try
        {
            await sender.SendAsync(Message(recipient.Address, settings), cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            var code = exception is SmtpCommandException refusal
                ? $" {(int)refusal.StatusCode} {refusal.ErrorCode}"
                : string.Empty;
            await output.WriteLineAsync(
                $"Poruka nije poslata: {exception.GetType().Name}{code}: {exception.Message}");
            return NotSent;
        }

        await output.WriteLineAsync(delivery == MailDelivery.Smtp
            ? "Servis je prihvatio poruku. Proveri sanduče (i neželjenu poštu) i da li link vodi pravo na tvoj domen."
            : "Poruka je upisana u folder.");
        return Sent;
    }

    // Poruka ima isti izgled kao prava, i link isti oblik (deo iza znaka #), da se vidi da li ga servis prepisuje.
    private static OutgoingMail Message(string recipient, MailSettings settings)
    {
        var address = $"{settings.LinkBaseUrl!.TrimEnd('/')}/privacy#provera=ceo-link";
        var content = new MailContent(
            "Probna poruka",
            "Ako je čitaš, slanje radi.",
            new MailBlock[]
            {
                new MailParagraph($"Ovo je probna poruka aplikacije {MailBranding.AppName}. Ako je čitaš, slanje radi."),
                new MailParagraph(
                    "Link ispod mora da vodi pravo na adresu aplikacije i da se završava sa #provera=ceo-link. "
                    + "Ako vodi na adresu servisa za poštu, uključeno je praćenje klikova i mora da se isključi:"),
                new MailAction("Otvori stranicu", address),
                // Tekst pod dugmetom je ono što se očekuje; servis sa praćenjem klikova menja samo adresu dugmeta.
                new MailParagraph($"Adresa dugmeta mora da glasi: {address}")
            });

        return new OutgoingMail(recipient, content.Subject, MailRenderer.Plain(content), MailRenderer.Html(content));
    }
}
