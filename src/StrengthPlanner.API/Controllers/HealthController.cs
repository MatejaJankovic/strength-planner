using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.API.Controllers;

/// <summary>
/// What a monitoring service asks every few minutes: is the site up, and can it reach its database.
///
/// Anonymous, because the monitor has no account. It says only "ok" or "unavailable": the reason (a refused
/// connection, a wrong address) is for the server's own logs, not for whoever asks. The connection check is the only
/// work it does, so it has a request limit of its own; one probe every few minutes is far below it.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/health")]
public class HealthController : ControllerBase
{
    /// <summary>How long the database may take to answer before the site counts as down.</summary>
    internal static readonly TimeSpan DatabaseTimeout = TimeSpan.FromSeconds(5);

    private readonly AppDbContext _db;
    private readonly TimeSpan _databaseTimeout;

    public HealthController(AppDbContext db)
        : this(db, DatabaseTimeout)
    {
    }

    /// <summary>For tests, which cannot wait five seconds for a database that does not answer.</summary>
    internal HealthController(AppDbContext db, TimeSpan databaseTimeout)
    {
        _db = db;
        _databaseTimeout = databaseTimeout;
    }

    // HEAD as well as GET: some monitoring services ask with HEAD unless told otherwise.
    [AcceptVerbs("GET", "HEAD")]
    [EnableRateLimiting("health")]
    public async Task<ActionResult<HealthStatusDto>> Get(CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(_databaseTimeout);

        // CanConnectAsync answers false for a refused connection, a failed name lookup and the driver's own timeout,
        // but it throws when the token fires. A database that is slow past the limit is a database that is not
        // available, so that is 503 too; the caller going away is not, and is left to propagate.
        bool reachable;
        try
        {
            reachable = await _db.Database.CanConnectAsync(limit.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            reachable = false;
        }

        return reachable
            ? new HealthStatusDto("ok")
            : StatusCode(StatusCodes.Status503ServiceUnavailable, new HealthStatusDto("unavailable"));
    }
}

/// <summary>The whole answer of the health check.</summary>
public sealed record HealthStatusDto(string Status);
