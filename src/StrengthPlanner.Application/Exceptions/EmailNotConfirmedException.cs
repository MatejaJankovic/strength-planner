namespace StrengthPlanner.Application.Exceptions;

/// <summary>
/// The password was right, and the address still has to be confirmed. Thrown only after the password
/// check, so it tells nothing to someone who does not know it.
/// </summary>
public class EmailNotConfirmedException : AuthException
{
    public const string Code = "email_not_confirmed";

    public EmailNotConfirmedException()
        : base("Potvrdi email adresu preko linka iz poruke, pa se prijavi.")
    {
    }
}
