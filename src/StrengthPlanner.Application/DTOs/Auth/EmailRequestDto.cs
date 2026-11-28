using System.ComponentModel.DataAnnotations;
using StrengthPlanner.Application.Security;

namespace StrengthPlanner.Application.DTOs.Auth;

/// <summary>An address a message was asked for. The answer never says whether it has an account.</summary>
public class EmailRequestDto
{
    [Required]
    [EmailAddress]
    [MaxLength(EmailPolicy.MaximumLength)]
    public string Email { get; set; } = string.Empty;
}
