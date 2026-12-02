using System.ComponentModel.DataAnnotations;
using StrengthPlanner.Application.Security;

namespace StrengthPlanner.Application.DTOs.Auth;

/// <summary>
/// A request to change the address of the signed-in account. The current password is asked for again:
/// the address is where a forgotten password is sent, so whoever holds a token left open on a phone must not
/// be able to move the account to a mailbox of their own.
/// </summary>
public class ChangeEmailDto
{
    [Required]
    [EmailAddress]
    [MaxLength(EmailPolicy.MaximumLength)]
    public string NewEmail { get; set; } = string.Empty;

    [Required]
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string CurrentPassword { get; set; } = string.Empty;
}
