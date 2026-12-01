namespace StrengthPlanner.API.Security;

/// <summary>
/// Who answers for the data on this server. Read from configuration (<c>Privacy__ControllerName</c>,
/// <c>Privacy__ContactEmail</c>) so that a person's name and address stay out of the repository.
/// </summary>
public class PrivacySettings
{
    public const string SectionName = "Privacy";

    public string? ControllerName { get; set; }

    public string? ContactEmail { get; set; }

    /// <summary>
    /// Whether this server backs its database up. <c>docker-compose.backup.yml</c> sets it together with
    /// the backup service, so the privacy notice cannot promise copies that are not made, or leave out
    /// ones that are.
    /// </summary>
    public bool Backups { get; set; }
}
