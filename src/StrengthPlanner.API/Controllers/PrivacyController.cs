using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using StrengthPlanner.API.Security;
using StrengthPlanner.Application.DTOs.Privacy;
using StrengthPlanner.Application.Security;
using StrengthPlanner.Infrastructure.Mail;

namespace StrengthPlanner.API.Controllers;

/// <summary>
/// Podaci koje politika privatnosti čita sa servera. Anonimno je: politiku mora da može da pročita i
/// neko ko tek odlučuje da li da napravi nalog.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/privacy")]
public class PrivacyController : AuthorizedControllerBase
{
    private readonly PrivacySettings _settings;
    private readonly MailSettings _mail;

    public PrivacyController(IOptions<PrivacySettings> settings, IOptions<MailSettings> mail)
    {
        _settings = settings.Value;
        _mail = mail.Value;
    }

    [HttpGet]
    public ActionResult<PrivacyNoticeDto> Get()
    {
        return new PrivacyNoticeDto
        {
            Version = PrivacyPolicy.Version,
            ControllerName = Configured(_settings.ControllerName),
            ContactEmail = Configured(_settings.ContactEmail),
            BackupsEnabled = _settings.Backups,
            EmailEnabled = _mail.Enabled,
            MailProviderName = _mail.Enabled ? Configured(_mail.ProviderName) : null,
            MailDataLocation = _mail.Enabled ? _mail.KnownDataLocation : null
        };
    }

    private static string? Configured(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
