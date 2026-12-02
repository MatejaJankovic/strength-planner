using Microsoft.Extensions.Options;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Application.Security;

namespace StrengthPlanner.Infrastructure.Mail;

public enum MailPermit
{
    Granted,

    /// <summary>This account has had enough messages of this kind for now.</summary>
    AccountLimit,

    /// <summary>The daily allowance for everyone is spent.</summary>
    DailyLimit
}

/// <summary>A counted message, so that one which was never delivered can be given back.</summary>
public record MailTicket(Guid UserId, AccountMailKind Kind, DateTimeOffset Time);

/// <summary>
/// Keeps one mailbox from being flooded and the mail service's daily allowance from being spent. The
/// limits per address of the request pipeline cannot do either: the requests can come from many places.
///
/// The notices about a changed password and about a changed address are never held back: each follows only a
/// reset or a confirmation, which are limited already, and they are how an owner learns that someone else did it. It still counts toward the day's total,
/// because the mail service counts it too.
///
/// Kept in memory, which is enough for one instance. It starts over when the app restarts.
/// </summary>
public class AccountMailThrottle
{
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);
    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    private readonly TimeProvider _clock;
    private readonly List<MailTicket> _lastDay = new();
    private readonly object _gate = new();

    private readonly int _messagesPerDay;

    public AccountMailThrottle(TimeProvider clock, IOptions<MailSettings> settings)
    {
        _clock = clock;
        _messagesPerDay = settings.Value.DailyLimit;
    }

    /// <summary>Whether this message may be sent now; if it may, it is counted under the ticket.</summary>
    public MailPermit TryAcquire(Guid userId, AccountMailKind kind, out MailTicket? ticket)
    {
        ticket = null;

        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            _lastDay.RemoveAll(sent => now - sent.Time >= Day);

            if (kind is AccountMailKind.PasswordChanged or AccountMailKind.EmailChanged)
            {
                ticket = new MailTicket(userId, kind, now);
                _lastDay.Add(ticket);
                return MailPermit.Granted;
            }

            var lately = _lastDay
                .Where(sent => sent.UserId == userId && sent.Kind == kind && now - sent.Time < Hour)
                .ToList();
            if (lately.Count >= AccountMailPolicy.MessagesPerAccountPerHour
                || lately.Any(sent => now - sent.Time < AccountMailPolicy.CooldownPerAccount))
            {
                return MailPermit.AccountLimit;
            }

            var shared = _messagesPerDay - AccountMailPolicy.DailyReserveForNewRecipients(_messagesPerDay);
            if (_lastDay.Count >= _messagesPerDay
                || (_lastDay.Count >= shared && _lastDay.Any(sent => sent.UserId == userId)))
            {
                return MailPermit.DailyLimit;
            }

            ticket = new MailTicket(userId, kind, now);
            _lastDay.Add(ticket);
            return MailPermit.Granted;
        }
    }

    public void Release(MailTicket ticket)
    {
        lock (_gate)
        {
            _lastDay.Remove(ticket);
        }
    }
}
