namespace StrengthPlanner.Application.Interfaces;

/// <summary>One plain-text message to one address.</summary>
public record OutgoingMail(string To, string Subject, string Body);

/// <summary>Delivers a message to the configured mail service. Throws when it could not.</summary>
public interface IMailSender
{
    Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken = default);
}
