using System.Collections.Concurrent;

namespace StrengthPlanner.Infrastructure.Authentication;

/// <summary>
/// Counts wrong passwords per account and per address, and refuses further guesses from that address for a while.
///
/// Identity's own lockout counts per account, so anyone who knows an address could lock its owner out of the account
/// by guessing five times, from anywhere, again and again. Here the same five guesses lock only the pair (account,
/// address): the guesser is stopped, and the owner signing in from their own address is not. Guessing spread over many
/// addresses is limited by the per-address request limit in front of the sign-in and by the address being a network
/// (see <c>HttpContextClientAddress</c>), not by this class.
///
/// The counts live in memory and the table has a size limit. A restart forgets the counts, which costs the owner
/// nothing; keeping them in the database would add a write to every wrong password.
/// </summary>
public sealed class PasswordGuessLimiter
{
    /// <summary>Wrong passwords from one address, for one account, before the next one is refused.</summary>
    public const int MaxFailures = 5;

    /// <summary>How long that address is refused for that account.</summary>
    public static readonly TimeSpan BlockedFor = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Failures older than this are not counted with new ones, and an untouched pair is forgotten after it. Without
    /// the first, one typo a day would be blocked on the fifth day; without the second the table would never shrink.
    /// </summary>
    public static readonly TimeSpan CountWindow = TimeSpan.FromMinutes(30);

    /// <summary>
    /// The most pairs kept. Past it a pair that is not already counted is not counted either: memory stays bounded and
    /// an owner is never refused because of it, at the price that someone with this many addresses is not slowed here.
    /// </summary>
    public const int MaxEntries = 100_000;

    private static readonly TimeSpan SweepEvery = TimeSpan.FromMinutes(1);
    private const string UnknownAddress = "unknown";

    private readonly ConcurrentDictionary<(Guid UserId, string Address), Entry> _entries = new();
    private readonly TimeProvider _clock;
    private long _lastSweepTicks;

    public PasswordGuessLimiter(TimeProvider clock)
    {
        _clock = clock;
        _lastSweepTicks = clock.GetUtcNow().UtcTicks;
    }

    /// <summary>How many pairs are being kept; for tests.</summary>
    internal int Count => _entries.Count;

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
        SweepIfDue(now);

        var key = Key(userId, address);
        if (!_entries.TryGetValue(key, out var entry))
        {
            if (_entries.Count >= MaxEntries)
            {
                return;
            }

            entry = _entries.GetOrAdd(key, _ => new Entry { LastTouched = now });
        }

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

            if (now - entry.LastTouched > CountWindow)
            {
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

    /// <summary>Removes old pairs, at most once a minute, so a flood of failures does not scan the table each time.</summary>
    private void SweepIfDue(DateTimeOffset now)
    {
        var last = Interlocked.Read(ref _lastSweepTicks);
        if (now.UtcTicks - last < SweepEvery.Ticks
            || Interlocked.CompareExchange(ref _lastSweepTicks, now.UtcTicks, last) != last)
        {
            return;
        }

        foreach (var (key, entry) in _entries)
        {
            lock (entry)
            {
                var stillBlocked = entry.BlockedUntil is { } until && now < until;
                if (!stillBlocked && now - entry.LastTouched > CountWindow)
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
