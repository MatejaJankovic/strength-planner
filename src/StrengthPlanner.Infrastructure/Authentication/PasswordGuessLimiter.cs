using System.Collections.Concurrent;

namespace StrengthPlanner.Infrastructure.Authentication;

/// <summary>
/// Counts wrong passwords per account and per address, and refuses further guesses from that address for a while.
///
/// Identity's own lockout counts per account, so anyone who knows an address could lock its owner out of the account
/// by guessing five times, from anywhere, again and again. Here the same five guesses lock only the pair (account,
/// address): the guesser is stopped, and the owner signing in from their own address is not. What stops guessing spread
/// over many addresses is the per-address request limit in front of the sign-in, not this class.
///
/// The counts live in memory. A restart forgets them, which gives a guesser five more tries, and costs the owner
/// nothing; keeping them in the database would add a write to every wrong password.
/// </summary>
public sealed class PasswordGuessLimiter
{
    /// <summary>Wrong passwords from one address, for one account, before the next one is refused.</summary>
    public const int MaxFailures = 5;

    /// <summary>How long that address is refused for that account.</summary>
    public static readonly TimeSpan BlockedFor = TimeSpan.FromMinutes(5);

    /// <summary>An untouched pair is forgotten after this long, so the table cannot grow without end.</summary>
    private static readonly TimeSpan ForgetAfter = TimeSpan.FromHours(24);

    private const int SweepAbove = 1000;
    private const string UnknownAddress = "unknown";

    private readonly ConcurrentDictionary<(Guid UserId, string Address), Entry> _entries = new();
    private readonly TimeProvider _clock;

    public PasswordGuessLimiter(TimeProvider clock)
    {
        _clock = clock;
    }

    /// <summary>Whether this address is being refused for this account right now.</summary>
    public bool IsBlocked(Guid userId, string? address)
    {
        if (!_entries.TryGetValue(Key(userId, address), out var entry))
        {
            return false;
        }

        lock (entry)
        {
            return entry.BlockedUntil is { } until && _clock.GetUtcNow() < until;
        }
    }

    /// <summary>Counts a wrong password; the fifth blocks the address for <see cref="BlockedFor"/>.</summary>
    public void RecordFailure(Guid userId, string? address)
    {
        var now = _clock.GetUtcNow();
        var entry = _entries.GetOrAdd(Key(userId, address), _ => new Entry());

        lock (entry)
        {
            if (entry.BlockedUntil is { } until)
            {
                if (now < until)
                {
                    // Already refused; the sign-in does not get this far, but a late caller must not extend it.
                    return;
                }

                entry.BlockedUntil = null;
                entry.Failures = 0;
            }

            entry.LastTouched = now;
            entry.Failures++;
            if (entry.Failures >= MaxFailures)
            {
                entry.BlockedUntil = now + BlockedFor;
                entry.Failures = 0;
            }
        }

        if (_entries.Count > SweepAbove)
        {
            Sweep(now);
        }
    }

    /// <summary>A right password clears what this address had counted against the account.</summary>
    public void Clear(Guid userId, string? address) => _entries.TryRemove(Key(userId, address), out _);

    /// <summary>
    /// Forgets every address for an account, as setting a new password through the link from the mail does: whoever
    /// holds that link has proved they own the account, wherever they are.
    /// </summary>
    public void ClearAccount(Guid userId)
    {
        foreach (var key in _entries.Keys.Where(key => key.UserId == userId))
        {
            _entries.TryRemove(key, out _);
        }
    }

    private void Sweep(DateTimeOffset now)
    {
        foreach (var (key, entry) in _entries)
        {
            lock (entry)
            {
                var stillBlocked = entry.BlockedUntil is { } until && now < until;
                if (!stillBlocked && now - entry.LastTouched > ForgetAfter)
                {
                    _entries.TryRemove(key, out _);
                }
            }
        }
    }

    private static (Guid, string) Key(Guid userId, string? address) =>
        (userId, string.IsNullOrWhiteSpace(address) ? UnknownAddress : address);

    private sealed class Entry
    {
        public int Failures;
        public DateTimeOffset? BlockedUntil;
        public DateTimeOffset LastTouched;
    }
}
