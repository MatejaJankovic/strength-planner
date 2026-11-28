using System.ComponentModel.DataAnnotations;
using StrengthPlanner.Application.Security;

namespace StrengthPlanner.Application.DTOs.Auth;

public class ResetPasswordDto : MailLinkDto
{
    [Required]
    [MinLength(PasswordPolicy.MinimumLength)]
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string NewPassword { get; set; } = string.Empty;
}
