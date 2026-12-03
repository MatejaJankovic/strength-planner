namespace StrengthPlanner.Application.Exceptions;

/// <summary>
/// The server was not told its own address, which a passkey is bound to, so it neither creates nor accepts one.
/// A state of the server, answered with 503.
/// </summary>
public class PasskeysNotConfiguredException : Exception
{
    public PasskeysNotConfiguredException()
        : base("Prijava otiskom ili licem na ovom serveru nije podešena.")
    {
    }
}
