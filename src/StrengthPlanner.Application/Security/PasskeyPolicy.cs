namespace StrengthPlanner.Application.Security;

/// <summary>Limits of sign-in with a passkey (a fingerprint or a face, checked by the lifter's own device).</summary>
public static class PasskeyPolicy
{
    public const int MaxPerAccount = 10;

    public const int MaxNameLength = 64;

    /// <summary>Said by a device that gave no name.</summary>
    public const string DefaultName = "Uređaj";

    /// <summary>A signed answer of a device is a few kilobytes; nothing larger is read.</summary>
    public const int MaxCredentialJsonLength = 64 * 1024;

    /// <summary>How long the device has to answer a challenge.</summary>
    public static readonly TimeSpan ChallengeLifetime = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Challenges kept at once. Asking for a sign-in challenge needs no account, so their number is bounded; the
    /// challenges for adding a device are bounded separately, so that flooding the first cannot push out the second.
    /// </summary>
    public const int MaxPendingSignIns = 500;

    public const int MaxPendingRegistrations = 100;
}
