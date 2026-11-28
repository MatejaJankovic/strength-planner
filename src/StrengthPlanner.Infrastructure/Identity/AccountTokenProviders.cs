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
