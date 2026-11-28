using StrengthPlanner.Application.DTOs.Auth;

namespace StrengthPlanner.Application.Interfaces;

/// <summary>What a visitor can do with a link from a message, without being signed in.</summary>
public interface IAccountRecoveryService
{
    /// <summary>Sets a new password with a reset link and signs out every device.</summary>
    /// <exception cref="Exceptions.AuthException">The link is not valid any more.</exception>
    Task ResetPasswordAsync(ResetPasswordDto dto);

    /// <summary>
    /// Marks the address of an account as confirmed and returns it. Following the link twice is not an
    /// error.
    /// </summary>
    /// <exception cref="Exceptions.AuthException">
    /// The link is not valid any more, or the password is not the account's.
    /// </exception>
    Task<string> ConfirmEmailAsync(ConfirmEmailDto dto);
}
