using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace StrengthPlanner.Tests;

/// <summary>
/// What the deployed API writes to its logs. Every SQL statement at Information filled them in
/// production, so the few lines that matter drowned and the rotation threw them away sooner.
/// </summary>
public class LoggingConfigurationTests
{
    private const string SqlCategory = "Microsoft.EntityFrameworkCore.Database.Command";

    [Fact]
    public void InProduction_SqlStatementsAreNotLogged_ButTheirFailuresAre()
    {
        var sql = Logger("appsettings.json", category: SqlCategory);

        Assert.False(sql.IsEnabled(LogLevel.Information));
        Assert.True(sql.IsEnabled(LogLevel.Warning));
    }

    [Fact]
    public void InProduction_TheApplicationsOwnMessagesStayAtInformation()
    {
        var own = Logger("appsettings.json", category: "StrengthPlanner.Infrastructure.Mail.AccountMailWorker");

        Assert.True(own.IsEnabled(LogLevel.Information));
    }

    [Fact]
    public void InDevelopment_SqlStatementsAreStillShown()
    {
        var sql = Logger("appsettings.json", "appsettings.Development.json", SqlCategory);

        Assert.True(sql.IsEnabled(LogLevel.Information));
    }

    /// <summary>A logger filtered the way the host filters it, from the settings files in this order.</summary>
    private static ILogger Logger(string settings, string? overrides = null, string category = "")
    {
        var builder = new ConfigurationBuilder().AddJsonFile(Find(settings));
        if (overrides is not null)
            builder.AddJsonFile(Find(overrides));

        var services = new ServiceCollection();
        services.AddLogging(logging => logging
            .AddConfiguration(builder.Build().GetSection("Logging"))
            .AddProvider(new EverythingProvider()));

        return services.BuildServiceProvider().GetRequiredService<ILoggerFactory>().CreateLogger(category);
    }

    private static string Find(string file)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "src", "StrengthPlanner.API", file);
            if (File.Exists(candidate))
                return candidate;
        }

        throw new FileNotFoundException($"'{file}' of the API was not found.");
    }

    /// <summary>A sink that accepts every level, so only the configured filters decide.</summary>
    private sealed class EverythingProvider : ILoggerProvider, ILogger
    {
        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
        }

        public void Dispose()
        {
        }
    }
}
