using StrengthPlanner.Application.Security;

namespace StrengthPlanner.Infrastructure.Authentication;

/// <summary>
/// JWT postavke (vezuju se na "Jwt" sekciju u appsettings).
/// Key je dev-only placeholder — u produkciji ide u tajne/environment.
/// </summary>
public class JwtSettings
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;

    /// <summary>Koliko minuta važi pristupni token.</summary>
    public int ExpiryMinutes { get; set; } = RefreshTokenPolicy.DefaultAccessTokenMinutes;

    /// <summary>Koliko minuta prijava traje bez ijednog obnavljanja.</summary>
    public int RefreshIdleMinutes { get; set; } = RefreshTokenPolicy.DefaultIdleMinutes;

    /// <summary>
    /// Why these settings cannot run, or null when they can.
    ///
    /// The session has to outlive the client's idle limit by one access token (see
    /// <see cref="RefreshTokenPolicy.DefaultIdleMinutes"/>); shorter, and the server signs out a
    /// lifter the phone still counts as active, with no message on the screen to say why.
    /// </summary>
    public string? LifetimeProblem()
    {
        if (ExpiryMinutes <= 0)
        {
            return "Jwt:ExpiryMinutes mora biti veće od nule.";
        }

        var shortest = RefreshTokenPolicy.SignOutAfterIdleMinutes + ExpiryMinutes;
        return RefreshIdleMinutes < shortest
            ? $"Jwt:RefreshIdleMinutes ({RefreshIdleMinutes}) mora biti bar {shortest}: "
              + $"{RefreshTokenPolicy.SignOutAfterIdleMinutes} minuta posle kojih telefon odjavljuje, "
              + $"plus trajanje pristupnog tokena ({ExpiryMinutes})."
            : null;
    }
}
