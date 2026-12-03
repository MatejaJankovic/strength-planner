namespace StrengthPlanner.Application.DTOs.Auth;

/// <summary>What the sign-in screens may offer on this server.</summary>
public class AuthOptionsDto
{
    /// <summary>
    /// Whether the server can send mail: then a forgotten password can be reset, and a new account has to
    /// confirm its address.
    /// </summary>
    public bool EmailEnabled { get; set; }

    /// <summary>Whether signing in with a passkey (fingerprint or face) is set up on this server.</summary>
    public bool PasskeysEnabled { get; set; }
}
