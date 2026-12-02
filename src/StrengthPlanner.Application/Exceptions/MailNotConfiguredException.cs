namespace StrengthPlanner.Application.Exceptions;

/// <summary>
/// The server has no mail configured, so a step that has to be proved through a message cannot be taken.
/// It is a state of the server, not a mistake of the visitor: it is answered with 503, like the requests for a
/// message are.
/// </summary>
public class MailNotConfiguredException : Exception
{
    public MailNotConfiguredException()
        : base("Slanje poruka na ovom serveru nije podešeno.")
    {
    }
}
