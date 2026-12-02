using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Infrastructure.Persistence;
using StrengthPlanner.API.Controllers;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// The page a monitoring service asks for. It must answer without an account, answer a HEAD as well as a GET (some
/// services ask with HEAD unless told otherwise), say "unavailable" when the database cannot be reached and nothing
/// more than that, and have a request limit of its own, since every anonymous call opens a connection.
/// </summary>
public class HealthEndpointTests
{
    private sealed class NobodySignedIn : ICurrentUser
    {
        public Guid? UserId => null;
    }

    private static MethodInfo Get => typeof(HealthController).GetMethod(nameof(HealthController.Get))!;

    [Fact]
    public void ItIsAnonymous_AndLimitedOnItsOwn()
    {
        Assert.NotNull(typeof(HealthController).GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Equal("health", Get.GetCustomAttribute<EnableRateLimitingAttribute>()?.PolicyName);
    }

    [Fact]
    public void ItAnswersGetAndHead_OnApiHealth()
    {
        var verbs = Get.GetCustomAttribute<AcceptVerbsAttribute>()!.HttpMethods;

        Assert.Contains("GET", verbs);
        Assert.Contains("HEAD", verbs);
        Assert.Equal("api/health", typeof(HealthController).GetCustomAttribute<RouteAttribute>()!.Template);
    }

    [Fact]
    public async Task WithADatabaseItCanReach_ItSaysOk()
    {
        using var database = new SqliteDatabase();
        await using var context = database.NewContext();

        var answer = await new HealthController(context).Get(CancellationToken.None);

        Assert.Equal("ok", answer.Value!.Status);
    }

    [Fact]
    public async Task WithADatabaseItCannotReach_ItSaysUnavailable_AndNothingElse()
    {
        // A database nobody listens on: the port is refused (about two seconds on Windows, within the five of the check).
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=2")
            .Options;
        await using var context = new AppDbContext(options, new NobodySignedIn());

        var answer = await new HealthController(context).Get(CancellationToken.None);

        var result = Assert.IsType<ObjectResult>(answer.Result);
        Assert.Equal(503, result.StatusCode);
        var body = Assert.IsType<HealthStatusDto>(result.Value);
        Assert.Equal("unavailable", body.Status);
        Assert.Equal(["Status"], typeof(HealthStatusDto).GetProperties().Select(property => property.Name));
    }

    /// <summary>
    /// A database that is slow past the limit is not available. The limit fires as a cancellation, which
    /// <c>CanConnectAsync</c> does not turn into false, so without handling it the check answered 500 and logged an error
    /// on every probe.
    /// </summary>
    [Fact]
    public async Task ADatabaseThatIsSlowPastTheLimit_SaysUnavailable_NotAnError()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=30")
            .Options;
        await using var context = new AppDbContext(options, new NobodySignedIn());

        var answer = await new HealthController(context, TimeSpan.Zero).Get(CancellationToken.None);

        Assert.Equal(503, Assert.IsType<ObjectResult>(answer.Result).StatusCode);
    }

    /// <summary>A visitor who goes away is not a database that is down.</summary>
    [Fact]
    public async Task AVisitorWhoGoesAway_IsNotReportedAsADatabaseThatIsDown()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=30")
            .Options;
        await using var context = new AppDbContext(options, new NobodySignedIn());
        using var gone = new CancellationTokenSource();
        await gone.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new HealthController(context).Get(gone.Token));
    }

    /// <summary>The limit is a named policy in Program.cs; the name in the attribute must be one that exists.</summary>
    [Fact]
    public void TheNamedPolicy_IsRegisteredInProgram()
    {
        var program = FindProgram();
        Assert.NotNull(program);
        Assert.Contains("HealthRateLimitPolicy = \"health\"", program);
        Assert.Contains("AddPolicy(HealthRateLimitPolicy", program);
    }

    private static string? FindProgram()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "src", "StrengthPlanner.API", "Program.cs");
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            directory = directory.Parent;
        }

        return null;
    }
}
