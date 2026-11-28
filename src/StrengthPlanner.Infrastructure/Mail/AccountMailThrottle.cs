using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Application.Security;

namespace StrengthPlanner.Infrastructure.Mail;

/// <summary>
/// Keeps one mailbox from being flooded and the mail service's daily allowance from being spent. The
/// limits per address of the request pipeline cannot do either: the requests can come from many places.
///
/// Kept in memory, which is enough for one instance. It starts over when the app restarts.
/// </summary>
public class AccountMailThrottle
{
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);
    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    private readonly TimeProvider _clock;
    private readonly Dictionary<(Guid, AccountMailKind), List<DateTimeOffset>> _perAccount = new();
    private readonly Queue<DateTimeOffset> _all = new();
    private readonly object _gate = new();

    public AccountMailThrottle(TimeProvider clock)
    {
        _clock = clock;
    }

    /// <summary>Whether this message may be sent now; if it may, it is counted.</summary>
    public bool TryAcquire(Guid userId, AccountMailKind kind)
    {
        lock (_gate)
        {
            var now = _clock.GetUtcNow();

            while (_all.Count > 0 && now - _all.Peek() >= Day)
                _all.Dequeue();

            if (_all.Count >= AccountMailPolicy.MessagesPerDay)
                return false;

            if (!_perAccount.TryGetValue((userId, kind), out var sent))
                _perAccount[(userId, kind)] = sent = new List<DateTimeOffset>();

            sent.RemoveAll(time => now - time >= Hour);

            if (sent.Count >= AccountMailPolicy.MessagesPerAccountPerHour
                || (sent.Count > 0 && now - sent[^1] < AccountMailPolicy.CooldownPerAccount))
            {
                return false;
            }

            sent.Add(now);
            _all.Enqueue(now);
            return true;
        }
    }
}
