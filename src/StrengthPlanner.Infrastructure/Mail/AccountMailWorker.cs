using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StrengthPlanner.Application.Interfaces;

namespace StrengthPlanner.Infrastructure.Mail;

/// <summary>
/// Sends the queued messages, one at a time, away from the requests that asked for them.
///
/// A failure is logged and the next message is taken: an exception leaving a background service would
/// stop the whole application. Logs carry the kind of message and the type of error, never the address,
/// the link or the text of the error, which often quotes the recipient.
/// </summary>
public class AccountMailWorker : BackgroundService
{
    private const int Attempts = 3;

    private readonly AccountMailQueue _queue;
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<AccountMailWorker> _logger;

    public AccountMailWorker(AccountMailQueue queue, IServiceScopeFactory scopes, ILogger<AccountMailWorker> logger)
    {
        _queue = queue;
        _scopes = scopes;
        _logger = logger;
    }

    /// <summary>Pause before a failed message is tried again, multiplied by the number of the attempt.</summary>
    internal TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(20);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var request in _queue.Requests.ReadAllAsync(stoppingToken))
        {
            await HandleAsync(request, stoppingToken);
        }
    }

    internal async Task HandleAsync(AccountMailRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            var mail = await scope.ServiceProvider.GetRequiredService<AccountMailComposer>().ComposeAsync(request);
            if (mail is null)
                return;

            var sender = scope.ServiceProvider.GetRequiredService<IMailSender>();

            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    await sender.SendAsync(mail, cancellationToken);
                    return;
                }
                catch (Exception exception) when (attempt < Attempts && !cancellationToken.IsCancellationRequested)
                {
                    _logger.LogWarning(
                        "Sending a {Kind} message failed ({Error}); attempt {Attempt} of {Attempts}.",
                        request.Kind, exception.GetType().Name, attempt, Attempts);
                    await Task.Delay(RetryDelay * attempt, cancellationToken);
                }
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError("A {Kind} message was not sent ({Error}).", request.Kind, exception.GetType().Name);
        }
    }
}
