using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StrengthPlanner.Application.Interfaces;

namespace StrengthPlanner.Infrastructure.Mail;

/// <summary>
/// A message asked for. By default the account is found by the address; with a <paramref name="UserId"/> the
/// account is named and <paramref name="Email"/> is only where the message goes.
/// </summary>
public record AccountMailRequest(AccountMailKind Kind, string Email, Guid? UserId = null);

/// <summary>
/// Requests waiting to be sent, held in memory. They are lost when the app restarts, and the visitor
/// asks again: keeping them would mean storing addresses, or tokens, somewhere else.
/// </summary>
public class AccountMailQueue : IAccountMail
{
    public const int Capacity = 100;

    private readonly Channel<AccountMailRequest> _channel;
    private readonly MailSettings _settings;

    public AccountMailQueue(IOptions<MailSettings> settings, ILogger<AccountMailQueue> logger)
    {
        _settings = settings.Value;

        // Pun red odbacuje novi zahtev umesto da zaustavi onoga ko ga šalje: zatrpavanje ne sme da
        // uspori prijavu i registraciju.
        _channel = Channel.CreateBounded<AccountMailRequest>(
            new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropWrite },
            dropped => logger.LogWarning("Mail queue is full; a {Kind} message was dropped.", dropped.Kind));
    }

    public bool Enabled => _settings.Enabled;

    public ChannelReader<AccountMailRequest> Requests => _channel.Reader;

    public void Queue(AccountMailKind kind, string email)
    {
        if (Enabled)
            _channel.Writer.TryWrite(new AccountMailRequest(kind, email));
    }

    public void Queue(AccountMailKind kind, Guid userId, string recipient)
    {
        if (Enabled)
            _channel.Writer.TryWrite(new AccountMailRequest(kind, recipient, userId));
    }
}
