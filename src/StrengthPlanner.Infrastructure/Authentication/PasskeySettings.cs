namespace StrengthPlanner.Infrastructure.Authentication;

/// <summary>
/// The address passkeys are bound to. Configured, never read from the request: a proxy passes on whatever Host and
/// Origin a client sends.
/// </summary>
public class PasskeySettings
{
    public const string SectionName = "Passkeys";

    /// <summary>The site's domain (the WebAuthn relying party id). Changing it makes every stored passkey useless.</summary>
    public string ServerDomain { get; set; } = string.Empty;

    /// <summary>The addresses the app is opened at, such as <c>https://example.com</c>.</summary>
    public string[] Origins { get; set; } = [];

    public bool Enabled => !string.IsNullOrWhiteSpace(ServerDomain) && Origins.Any(origin => !string.IsNullOrWhiteSpace(origin));

    public bool Allows(string origin) =>
        Origins.Any(allowed => string.Equals(allowed.TrimEnd('/'), origin, StringComparison.OrdinalIgnoreCase));
}
