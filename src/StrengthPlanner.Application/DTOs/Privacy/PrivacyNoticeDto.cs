namespace StrengthPlanner.Application.DTOs.Privacy;

/// <summary>
/// The parts of the privacy notice that belong to the server it is shown on: who runs it and which
/// version of the text applies.
/// </summary>
public class PrivacyNoticeDto
{
    public string Version { get; set; } = string.Empty;

    /// <summary>Null when this server has not been configured with it.</summary>
    public string? ControllerName { get; set; }

    /// <summary>Null when this server has not been configured with it.</summary>
    public string? ContactEmail { get; set; }

    /// <summary>Whether the database is backed up, which decides how long deleted data lives on.</summary>
    public bool BackupsEnabled { get; set; }

    /// <summary>Whether this server sends mail, which makes a mail service a recipient of addresses.</summary>
    public bool EmailEnabled { get; set; }

    /// <summary>Name of that mail service. Null when no mail is sent.</summary>
    public string? MailProviderName { get; set; }

    /// <summary>
    /// Where that service keeps the data, <c>EU</c> or <c>US</c>. Null when no mail is sent or the server
    /// does not say.
    /// </summary>
    public string? MailDataLocation { get; set; }
}
