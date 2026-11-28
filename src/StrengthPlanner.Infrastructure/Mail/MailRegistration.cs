using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StrengthPlanner.Application.Interfaces;

namespace StrengthPlanner.Infrastructure.Mail;

public static class MailRegistration
{
    public static IServiceCollection AddAccountMail(
        this IServiceCollection services,
        IConfiguration configuration,
        bool isDevelopment)
    {
        var section = configuration.GetSection(MailSettings.SectionName);

        // Provera pri pokretanju: napola popunjena pošta zaustavlja server umesto da tiho ne šalje.
        var delivery = (section.Get<MailSettings>() ?? new MailSettings()).Validate(isDevelopment);

        services.Configure<MailSettings>(section);
        services.AddSingleton<AccountMailQueue>();
        services.AddSingleton<IAccountMail>(provider => provider.GetRequiredService<AccountMailQueue>());
        services.AddSingleton<AccountMailThrottle>();
        services.AddScoped<AccountMailComposer>();

        if (delivery == MailDelivery.PickupDirectory)
            services.AddSingleton<IMailSender, PickupDirectoryMailSender>();
        else
            services.AddSingleton<IMailSender, SmtpMailSender>();

        if (delivery != MailDelivery.Disabled)
        {
            services.AddHostedService<AccountMailWorker>();
            services.AddHostedService<UnconfirmedAccountCleanup>();
        }

        return services;
    }
}
