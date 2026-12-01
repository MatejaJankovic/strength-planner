namespace StrengthPlanner.Application.Interfaces;

/// <summary>
/// One message to one address. <paramref name="Body"/> is plain text and is always sent; the HTML version,
/// when there is one, goes beside it and says the same.
/// </summary>
public record OutgoingMail(string To, string Subject, string Body, string? HtmlBody = null);

/// <summary>Delivers a message to the configured mail service. Throws when it could not.</summary>
public interface IMailSender
{
    Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken = default);
}
