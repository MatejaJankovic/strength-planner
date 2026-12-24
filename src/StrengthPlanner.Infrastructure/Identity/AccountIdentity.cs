using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StrengthPlanner.Application.Security;
using StrengthPlanner.Infrastructure.Authentication;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.Identity;

public static class AccountIdentity
{
    /// <summary>
    /// Identity as the application runs it. Tests call this too, so a rule or a token provider that is
    /// configured only for them cannot pass.
    /// </summary>
    public static IServiceCollection AddAccountIdentity(this IServiceCollection services)
    {
        // ASP.NET Identity (bez cookie UI-ja; login ide preko UserManager + JWT).
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;

                // Šest znakova bez ijedne dodatne provere je prihvatalo i "123456".
                // Dužina je jedina mera koja stvarno otežava pogađanje, pa se podiže; za
                // uslove složenosti se i dalje ne traži ništa skriveno od korisnika, jer
                // ih UI ne komunicira i jer teraju ljude na predvidive obrasce.
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireDigit = false;
                options.Password.RequiredLength = PasswordPolicy.MinimumLength;

                // Pogađanje lozinke ograničava PasswordGuessLimiter, po paru (nalog, adresa). Identity-jevo
                // zaključavanje je po nalogu, pa bi ko god zna adresu mogao da zaključa vlasnika.
                options.Lockout.AllowedForNewUsers = false;

                options.Tokens.PasswordResetTokenProvider = PasswordResetTokenOptions.ProviderName;
                options.Tokens.EmailConfirmationTokenProvider = EmailConfirmationTokenOptions.ProviderName;
                options.Tokens.ChangeEmailTokenProvider = EmailChangeTokenOptions.ProviderName;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddErrorDescriber<SerbianIdentityErrors>()
            .AddTokenProvider<PasswordResetTokenProvider>(PasswordResetTokenOptions.ProviderName)
            .AddTokenProvider<EmailConfirmationTokenProvider>(EmailConfirmationTokenOptions.ProviderName)
            .AddTokenProvider<EmailChangeTokenProvider>(EmailChangeTokenOptions.ProviderName);

        // Lozinke hešira Identity (PBKDF2-HMAC-SHA512, so po lozinci). Broj iteracija je
        // jedini deo koji ima smisla dizati: on određuje koliko košta pogađanje ako baza
        // ikada iscuri. .NET 8 podrazumeva 100.000; OWASP za SHA-512 preporučuje 210.000.
        //
        // Izmena je unazad kompatibilna — broj iteracija je upisan u sam heš, pa se
        // zatečene lozinke i dalje proveravaju svojim starim brojem. Cena je jedno
        // heširanje po prijavi, a ne po zahtevu.
        services.Configure<PasswordHasherOptions>(options =>
        {
            options.IterationCount = 210_000;
        });

        // Passkeys: Identity's handler used directly, because its SignInManager keeps the challenge in a cookie
        // and this API has none. The site's address comes from configuration (PasskeySettings).
        services.AddScoped<IPasskeyHandler<ApplicationUser>, PasskeyHandler<ApplicationUser>>();
        services.AddOptions<IdentityPasskeyOptions>()
            .Configure<IOptions<PasskeySettings>>((options, settings) =>
            {
                options.ServerDomain = settings.Value.ServerDomain;
                // Signing in without typing an address needs a passkey the device can offer by itself, and one
                // the device unlocks only after checking who holds it.
                options.ResidentKeyRequirement = "required";
                options.UserVerificationRequirement = "required";
                options.ValidateOrigin = context =>
                    ValueTask.FromResult(!context.CrossOrigin && settings.Value.Allows(context.Origin));
            });

        return services;
    }
}
