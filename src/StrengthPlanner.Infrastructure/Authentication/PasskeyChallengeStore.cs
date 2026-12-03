using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using StrengthPlanner.Application.Security;

namespace StrengthPlanner.Infrastructure.Authentication;

/// <summary>What the server remembers between sending a challenge and receiving the answer.</summary>
/// <param name="State">The handler's state. It is neither signed nor encrypted, so it never leaves the server.</param>
/// <param name="UserId">The account adding a device; null for a sign-in.</param>
/// <param name="SecurityStamp">The account's stamp when the device was asked for: a new password voids the request.</param>
public sealed record PasskeyChallenge(string State, Guid? UserId, string? SecurityStamp, DateTimeOffset ExpiresAt);

/// <summary>
/// Challenges waiting for an answer, kept in memory: each is answered once and expires. A restart forgets them,
/// which costs the lifter one more tap. One instance of the server is assumed, as elsewhere.
/// </summary>
public sealed class PasskeyChallengeStore
{
    private readonly TimeProvider _clock;
    private readonly object _gate = new();
    private readonly Dictionary<string, PasskeyChallenge> _signIns = new();
    private readonly Dictionary<string, PasskeyChallenge> _registrations = new();

    public PasskeyChallengeStore(TimeProvider clock)
    {
        _clock = clock;
    }

    public string AddSignIn(string state) =>
        Add(_signIns, PasskeyPolicy.MaxPendingSignIns, state, userId: null, securityStamp: null);

    public string AddRegistration(string state, Guid userId, string securityStamp) =>
        Add(_registrations, PasskeyPolicy.MaxPendingRegistrations, state, userId, securityStamp);

    public PasskeyChallenge? TakeSignIn(string requestId) => Take(_signIns, requestId);

    public PasskeyChallenge? TakeRegistration(string requestId) => Take(_registrations, requestId);

    private string Add(
        Dictionary<string, PasskeyChallenge> challenges,
        int capacity,
        string state,
        Guid? userId,
        string? securityStamp)
    {
        var requestId = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            foreach (var expired in challenges.Where(pair => pair.Value.ExpiresAt <= now).Select(pair => pair.Key).ToList())
            {
                challenges.Remove(expired);
            }

            while (challenges.Count >= capacity)
            {
                challenges.Remove(challenges.MinBy(pair => pair.Value.ExpiresAt).Key);
            }

            challenges[requestId] = new PasskeyChallenge(state, userId, securityStamp, now + PasskeyPolicy.ChallengeLifetime);
        }

        return requestId;
    }

    private PasskeyChallenge? Take(Dictionary<string, PasskeyChallenge> challenges, string requestId)
    {
        lock (_gate)
        {
            return challenges.Remove(requestId, out var challenge) && challenge.ExpiresAt > _clock.GetUtcNow()
                ? challenge
                : null;
        }
    }
}
