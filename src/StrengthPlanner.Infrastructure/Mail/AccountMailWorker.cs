using MailKit.Net.Smtp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StrengthPlanner.Application.Interfaces;

namespace StrengthPlanner.Infrastructure.Mail;

/// <summary>
/// Sends the queued messages away from the requests that asked for them, a few at a time, so a message
/// waiting to be tried again does not hold up the others.
///
/// A failure is logged and the next message is taken: an exception leaving a background service would
/// stop the whole application. Logs carry the kind of message and the type of error, never the address,
/// the link or the text of the error, which often quotes the recipient.
/// </summary>
public class AccountMailWorker : BackgroundService
{
    private const int Attempts = 3;
    private const int Senders = 4;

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

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        return Parallel.ForEachAsync(
            _queue.Requests.ReadAllAsync(stoppingToken),
            new ParallelOptions { MaxDegreeOfParallelism = Senders, CancellationToken = stoppingToken },
            async (request, cancellationToken) => await HandleAsync(request, cancellationToken));
    }

    // Odgovor 5xx je konačan (npr. adresa ne postoji); ponavljanje ne može da ga promeni.
    private static bool IsWorthRetrying(Exception exception) =>
        exception is not SmtpCommandException { StatusCode: >= (SmtpStatusCode)500 };

    internal async Task HandleAsync(AccountMailRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            var composed = await scope.ServiceProvider.GetRequiredService<AccountMailComposer>()
                .ComposeAsync(request);
            if (composed is null)
                return;

            var sender = scope.ServiceProvider.GetRequiredService<IMailSender>();

            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    await sender.SendAsync(composed.Mail, cancellationToken);
                    return;
                }
                catch (Exception exception) when (attempt < Attempts && IsWorthRetrying(exception)
                                                  && !cancellationToken.IsCancellationRequested)
                {
                    _logger.LogWarning(
                        "Sending a {Kind} message failed ({Error}); attempt {Attempt} of {Attempts}.",
                        request.Kind, exception.GetType().Name, attempt, Attempts);
                    await Task.Delay(RetryDelay * attempt, cancellationToken);
                }
                catch (Exception exception)
                {
                    // Poruka koja nije otišla zbog prolazne smetnje ne troši korisnikovo ograničenje. Konačno
                    // odbijena i dalje se računa: inače bi svaki novi zahtev opet slao na istu adresu.
                    if (composed.Ticket is not null && IsWorthRetrying(exception))
                        scope.ServiceProvider.GetRequiredService<AccountMailThrottle>().Release(composed.Ticket);
                    throw;
                }
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError("A {Kind} message was not sent ({Error}).", request.Kind, exception.GetType().Name);
        }
    }
}
