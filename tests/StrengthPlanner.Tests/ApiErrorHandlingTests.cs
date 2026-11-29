using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StrengthPlanner.API.Errors;
using StrengthPlanner.Application.Exceptions;

namespace StrengthPlanner.Tests;

/// <summary>
/// Isti lanac koji Program sklapa za greške, nad zahtevom čiji kraj baca izuzetak. Očekivano
/// odbijanje ne sme da ostane zapisano kao greška, a prava greška ne sme da prestane da bude.
/// </summary>
public class ApiErrorHandlingTests
{
    [Theory]
    [InlineData(TrainingLogErrorType.Validation, 400, "Validation failed.")]
    [InlineData(TrainingLogErrorType.NotFound, 404, "Resource was not found.")]
    [InlineData(TrainingLogErrorType.Conflict, 409, "Request conflicts with current state.")]
    public async Task ARefusal_IsAnswered_AndLoggedOnceAsInformation(
        TrainingLogErrorType errorType,
        int status,
        string title)
    {
        var outcome = await RunAsync(new TrainingLogException(errorType, "Zašto je odbijeno."));

        AssertProblem(outcome, status, title, detail: title);
        var entry = Assert.Single(outcome.Log);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal($"POST /api/probe refused with {status}: Zašto je odbijeno.", entry.Message);
        Assert.Null(entry.Exception);
    }

    [Fact]
    public async Task ARefusedTemplateOrBlock_IsA400_LoggedAsInformation()
    {
        var outcome = await RunAsync(new MesocycleGenerationException("Šablon ne postoji."));

        AssertProblem(outcome, 400, "Mesocycle generation failed.", "Mesocycle generation failed.");
        Assert.Equal(LogLevel.Information, Assert.Single(outcome.Log).Level);
    }

    [Fact]
    public async Task InDevelopment_TheAnswerCarriesTheReason()
    {
        var outcome = await RunAsync(
            new TrainingLogException(TrainingLogErrorType.Conflict, "Zašto je odbijeno."),
            includeDetails: true);

        AssertProblem(outcome, 409, "Request conflicts with current state.", "Zašto je odbijeno.");
    }

    /// <summary>Naziv koji je korisnik uneo ume da stoji u razlogu i ne sme da napravi nov red zapisa.</summary>
    [Fact]
    public async Task ALineBreakInTheReason_DoesNotStartANewLogLine()
    {
        var outcome = await RunAsync(new MesocycleGenerationException("Dan \"A\r\nlažni red\" ponavlja vežbu."));

        Assert.Equal(
            "POST /api/probe refused with 400: Dan \"A lažni red\" ponavlja vežbu.",
            Assert.Single(outcome.Log).Message);
    }

    [Theory]
    [InlineData(typeof(InvalidOperationException), 500, "Unexpected server error.")]
    // Argument koji domen odbije znači da ga provera zahteva nije zaustavila: i to je za zapis o grešci.
    [InlineData(typeof(ArgumentException), 400, "Invalid request.")]
    [InlineData(typeof(UnauthorizedAccessException), 401, "Unauthorized.")]
    public async Task AnythingElse_IsAnswered_AndStillLoggedAsAnError(Type type, int status, string title)
    {
        var exception = (Exception)Activator.CreateInstance(type, "Nešto je puklo.")!;

        var outcome = await RunAsync(exception);

        AssertProblem(outcome, status, title, detail: title);
        var entry = Assert.Single(outcome.Log, entry => entry.Level >= LogLevel.Warning);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Same(exception, entry.Exception);
    }

    private static void AssertProblem(Outcome outcome, int status, string title, string detail)
    {
        Assert.Equal(status, outcome.Status);
        using var body = JsonDocument.Parse(outcome.Body);
        Assert.Equal(status, body.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(title, body.RootElement.GetProperty("title").GetString());
        Assert.Equal(detail, body.RootElement.GetProperty("detail").GetString());
        Assert.Equal("/api/probe", body.RootElement.GetProperty("instance").GetString());
    }

    private static async Task<Outcome> RunAsync(Exception thrown, bool includeDetails = false)
    {
        var log = new RecordingLoggerProvider();
        var listener = new DiagnosticListener("test");
        var services = new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(log).SetMinimumLevel(LogLevel.Information))
            .AddSingleton(listener)
            .AddSingleton<DiagnosticSource>(listener)
            .AddOptions()
            .AddMetrics()
            .BuildServiceProvider();

        var app = new ApplicationBuilder(services);
        app.UseApiErrorHandling(includeDetails);
        app.Run(_ => throw thrown);
        var pipeline = app.Build();

        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = "POST";
        context.Request.Path = "/api/probe";
        var body = new MemoryStream();
        context.Response.Body = body;

        await pipeline(context);

        return new Outcome(context.Response.StatusCode, System.Text.Encoding.UTF8.GetString(body.ToArray()), log.Entries);
    }

    private sealed record Outcome(int Status, string Body, IReadOnlyList<Entry> Log);

    private sealed record Entry(LogLevel Level, string Message, Exception? Exception);

    private sealed class RecordingLoggerProvider : ILoggerProvider
    {
        public List<Entry> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => new Recorder(Entries);

        public void Dispose()
        {
        }

        private sealed class Recorder(List<Entry> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter) =>
                entries.Add(new Entry(logLevel, formatter(state, exception), exception));
        }
    }
}
