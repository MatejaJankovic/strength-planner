using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using MimeKit.Utils;
using StrengthPlanner.Application.Interfaces;

namespace StrengthPlanner.Infrastructure.Mail;

internal static class MailMessages
{
    // Tekst je uvek tu, a HTML ide uz njega: klijent bira šta prikazuje. Logo je deo poruke (cid:), pa se
    // ništa ne učitava sa spoljašnje adrese.
    private static MimeEntity BuildBody(OutgoingMail mail)
    {
        if (mail.HtmlBody is null)
            return new TextPart("plain") { Text = mail.Body };

        var builder = new BodyBuilder { TextBody = mail.Body, HtmlBody = mail.HtmlBody };
        if (mail.HtmlBody.Contains($"cid:{MailBranding.LogoContentId}", StringComparison.Ordinal))
        {
            var logo = builder.LinkedResources.Add("logo.png", EmailLogo.Bytes, ContentType.Parse("image/png"));
            logo.ContentId = MailBranding.LogoContentId;
        }

        return builder.ToMessageBody();
    }

    public static MimeMessage Build(OutgoingMail mail, string from)
    {
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(from));
        message.To.Add(MailboxAddress.Parse(mail.To));
        message.Subject = mail.Subject;
        // Bez ovoga ID poruke nosi ime mašine, a to je u kontejneru nasumičan niz.
        message.MessageId = MimeUtils.GenerateMessageId(((MailboxAddress)message.From[0]).Domain);
        // Automatski odgovori ("na odmoru sam") se na ovako označenu poruku ne šalju.
        message.Headers.Add(HeaderId.AutoSubmitted, "auto-generated");
        message.Body = BuildBody(mail);
        return message;
    }
}

/// <summary>Sends over SMTP with STARTTLS. A server that does not offer it gets no password and no mail.</summary>
public class SmtpMailSender : IMailSender
{
    private readonly MailSettings _settings;

    public SmtpMailSender(IOptions<MailSettings> settings)
    {
        _settings = settings.Value;
    }

    /// <summary>
    /// How long the server may take to answer. It covers connecting and every later reply, so a server that
    /// goes silent at any step costs one sender at most this long.
    /// </summary>
    internal TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>For tests, which talk to a server with a certificate of their own.</summary>
    internal Action<SmtpClient>? PrepareClient { get; set; }

    public async Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken = default)
    {
        using var client = new SmtpClient { Timeout = (int)Timeout.TotalMilliseconds };
        PrepareClient?.Invoke(client);

        // `StartTls`, a ne `StartTlsWhenAvailable`: drugo bi tiho prešlo na nešifrovan prenos.
        await client.ConnectAsync(_settings.Host!, _settings.Port, SecureSocketOptions.StartTls, cancellationToken);
        await client.AuthenticateAsync(_settings.User!, _settings.Password!, cancellationToken);
        using var message = MailMessages.Build(mail, _settings.From!);
        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);
    }
}

/// <summary>
/// Writes each message as an <c>.eml</c> file, to try the flows without a mail service. The files hold
/// working links, which is why <see cref="MailSettings.Validate"/> refuses this outside development.
/// </summary>
public class PickupDirectoryMailSender : IMailSender
{
    private readonly MailSettings _settings;

    public PickupDirectoryMailSender(IOptions<MailSettings> settings)
    {
        _settings = settings.Value;
    }

    public async Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_settings.PickupDirectory!);
        var path = Path.Combine(
            _settings.PickupDirectory!, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.eml");

        using var message = MailMessages.Build(mail, _settings.From!);
        await message.WriteToAsync(path, cancellationToken);
    }
}
