using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StrengthPlanner.Application.Security;

namespace StrengthPlanner.Infrastructure.Identity;

// Dva odvojena davaoca tokena, jer jedan Identity davalac ima jedan rok. Oba koriste zaštitu podataka:
// token nosi bezbednosni pečat naloga, pa ga promena lozinke poništava. Kodovi izvedeni iz pečata
// (Email i TOTP davaoci) namerno se ne koriste, jer pečat stoji i u svakom pristupnom tokenu.

public class PasswordResetTokenOptions : DataProtectionTokenProviderOptions
{
    public const string ProviderName = "PasswordReset";

    public PasswordResetTokenOptions()
    {
        Name = ProviderName;
        TokenLifespan = AccountMailPolicy.PasswordResetLifetime;
    }
}

public class PasswordResetTokenProvider : DataProtectorTokenProvider<ApplicationUser>
{
    public PasswordResetTokenProvider(
        IDataProtectionProvider dataProtection,
        IOptions<PasswordResetTokenOptions> options,
        ILogger<DataProtectorTokenProvider<ApplicationUser>> logger)
        : base(dataProtection, options, logger)
    {
    }
}

public class EmailChangeTokenOptions : DataProtectionTokenProviderOptions
{
    public const string ProviderName = "EmailChange";

    public EmailChangeTokenOptions()
    {
        Name = ProviderName;
        TokenLifespan = AccountMailPolicy.EmailChangeLifetime;
    }
}

/// <summary>
/// The token of a change of address. Identity's own provider for it (the one named "Email") derives a code from the
/// security stamp, which these providers do not use, and it has no lifetime of ours; this one is the same as the
/// others, so the link dies with a password change and with its own 24 hours.
/// </summary>
public class EmailChangeTokenProvider : DataProtectorTokenProvider<ApplicationUser>
{
    public EmailChangeTokenProvider(
        IDataProtectionProvider dataProtection,
        IOptions<EmailChangeTokenOptions> options,
        ILogger<DataProtectorTokenProvider<ApplicationUser>> logger)
        : base(dataProtection, options, logger)
    {
    }
}

public class EmailConfirmationTokenOptions : DataProtectionTokenProviderOptions
{
    public const string ProviderName = "EmailConfirmation";

    public EmailConfirmationTokenOptions()
    {
        Name = ProviderName;
        TokenLifespan = AccountMailPolicy.ConfirmationLifetime;
    }
}

public class EmailConfirmationTokenProvider : DataProtectorTokenProvider<ApplicationUser>
{
    public EmailConfirmationTokenProvider(
        IDataProtectionProvider dataProtection,
        IOptions<EmailConfirmationTokenOptions> options,
        ILogger<DataProtectorTokenProvider<ApplicationUser>> logger)
        : base(dataProtection, options, logger)
    {
    }
}
