using System.ComponentModel.DataAnnotations;
using StrengthPlanner.Application.Security;

namespace StrengthPlanner.Application.DTOs.Auth;

/// <summary>
/// Confirming an address takes the link and the password chosen at registration. The link alone is not
/// enough: someone who registered another person's address would have their own password activated by
/// the owner of that address pressing the button.
/// </summary>
public class ConfirmEmailDto : MailLinkDto
{
    [Required]
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string Password { get; set; } = string.Empty;
}
