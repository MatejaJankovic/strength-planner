using System.ComponentModel.DataAnnotations;
using StrengthPlanner.Application.Security;

namespace StrengthPlanner.Application.DTOs.Auth;

/// <summary>A challenge for the device: what to hand to the browser, and the name to answer it under.</summary>
public class PasskeyOptionsDto
{
    public string RequestId { get; set; } = string.Empty;

    /// <summary>The WebAuthn options, as JSON.</summary>
    public string OptionsJson { get; set; } = string.Empty;
}

/// <summary>A device's answer to a sign-in challenge.</summary>
public class PasskeyAnswerDto
{
    [Required]
    [MaxLength(128)]
    public string RequestId { get; set; } = string.Empty;

    /// <summary>The WebAuthn credential the browser returned, as JSON.</summary>
    [Required]
    [MaxLength(PasskeyPolicy.MaxCredentialJsonLength)]
    public string CredentialJson { get; set; } = string.Empty;
}

/// <summary>
/// A request to add a device. The password is asked for again: otherwise whoever holds a sign-in left open on a
/// phone could add a device of their own and keep the account after the owner's sign-ins end.
/// </summary>
public class PasskeyCreationRequestDto
{
    [Required]
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string CurrentPassword { get; set; } = string.Empty;
}

/// <summary>A new device's answer, with the name the lifter gave it.</summary>
public class NewPasskeyDto : PasskeyAnswerDto
{
    [MaxLength(PasskeyPolicy.MaxNameLength)]
    public string? Name { get; set; }
}

public class PasskeyDto
{
    /// <summary>The credential id, base64url.</summary>
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}
