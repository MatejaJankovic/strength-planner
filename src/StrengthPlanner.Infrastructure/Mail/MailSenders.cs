using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using StrengthPlanner.Application.Interfaces;

namespace StrengthPlanner.Infrastructure.Mail;

internal static class MailMessages
{
    public static MimeMessage Build(OutgoingMail mail, string from)
    {
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(from));
        message.To.Add(MailboxAddress.Parse(mail.To));
        message.Subject = mail.Subject;
        message.Body = new TextPart("plain") { Text = mail.Body };
        return message;
    }
}

/// <summary>Sends over SMTP with STARTTLS. A server that does not offer it gets no password and no mail.</summary>
public class SmtpMailSender : IMailSender
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly MailSettings _settings;

    public SmtpMailSender(IOptions<MailSettings> settings)
    {
        _settings = settings.Value;
    }

    public async Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken = default)
    {
        using var client = new SmtpClient { Timeout = (int)Timeout.TotalMilliseconds };

        // `StartTls`, a ne `StartTlsWhenAvailable`: drugo bi tiho prešlo na nešifrovan prenos.
        await client.ConnectAsync(_settings.Host!, _settings.Port, SecureSocketOptions.StartTls, cancellationToken);
        await client.AuthenticateAsync(_settings.User!, _settings.Password!, cancellationToken);
        await client.SendAsync(MailMessages.Build(mail, _settings.From!), cancellationToken);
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
