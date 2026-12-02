using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StrengthPlanner.Application.Security;
using StrengthPlanner.Infrastructure.Identity;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Infrastructure.Mail;

/// <summary>
/// Deletes accounts whose address was asked to be confirmed and never was. Nobody could sign in to them.
/// Accounts made while mail was off are not asked, so they are never touched, and nothing is deleted
/// while mail is off, because nobody could confirm then.
/// </summary>
public class UnconfirmedAccountCleanup : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopes;
    private readonly TimeProvider _clock;
    private readonly MailSettings _settings;
    private readonly ILogger<UnconfirmedAccountCleanup> _logger;

    public UnconfirmedAccountCleanup(
        IServiceScopeFactory scopes,
        TimeProvider clock,
        IOptions<MailSettings> settings,
        ILogger<UnconfirmedAccountCleanup> logger)
    {
        _scopes = scopes;
        _clock = clock;
        _settings = settings.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_settings.Enabled)
            return;

        using var timer = new PeriodicTimer(Interval, _clock);
        do
        {
            try
            {
                await DeleteExpiredAsync(stoppingToken);
                await ClearExpiredPendingAddressesAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(exception, "Deleting unconfirmed accounts failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>
    /// Forgets the address of a change that was never confirmed, once its link has expired. The privacy notice says
    /// it is kept 24 hours at most; without this it stayed on the account until the next request or cancellation.
    /// </summary>
    internal async Task<int> ClearExpiredPendingAddressesAsync(CancellationToken cancellationToken)
    {
        if (!_settings.Enabled)
            return 0;

        var before = _clock.GetUtcNow().UtcDateTime - AccountMailPolicy.EmailChangeLifetime;
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Users
            .Where(user => user.PendingEmail != null
                           && (user.PendingEmailRequestedAtUtc == null || user.PendingEmailRequestedAtUtc < before))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(user => user.PendingEmail, (string?)null)
                    .SetProperty(user => user.PendingEmailRequestedAtUtc, (DateTime?)null),
                cancellationToken);
    }

    internal async Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        if (!_settings.Enabled)
            return 0;

        var before = _clock.GetUtcNow().UtcDateTime - AccountMailPolicy.UnconfirmedAccountLifetime;
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var expired = await db.Users.AsNoTracking()
            .Where(user => !user.EmailConfirmed
                           && user.EmailConfirmationRequestedAtUtc != null
                           && user.EmailConfirmationRequestedAtUtc < before)
            .Select(user => user.Id)
            .ToListAsync(cancellationToken);

        var deleted = 0;
        foreach (var id in expired)
        {
            // Svaki nalog u svom opsegu, i ponovo pročitan: mogao je da bude potvrđen u međuvremenu.
            await using var perAccount = _scopes.CreateAsyncScope();
            var users = perAccount.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByIdAsync(id.ToString());
            if (user is null || user.EmailConfirmed)
                continue;

            await perAccount.ServiceProvider.GetRequiredService<AccountEraser>().EraseAsync(user, cancellationToken);
            deleted++;
        }

        if (deleted > 0)
            _logger.LogInformation("Deleted {Count} accounts whose address was never confirmed.", deleted);

        return deleted;
    }
}
