using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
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

    /// <summary>Iza odbijanja koje nosi drugi izuzetak stoji kvar, pa mora da ostane u zapisu o greškama.</summary>
    [Fact]
    public async Task ARefusalThatWrapsAFault_IsStillLoggedAsAnError()
    {
        var fault = new MesocycleGenerationException("Vežbe šablona nisu u bazi.", new InvalidOperationException("seed"));

        var outcome = await RunAsync(fault);

        AssertProblem(outcome, 400, "Mesocycle generation failed.", "Mesocycle generation failed.");
        var entry = Assert.Single(outcome.Log, entry => entry.Level >= LogLevel.Warning);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Same(fault, entry.Exception);
    }

    /// <summary>Odbijen odgovor ne sme da nosi zaglavlja koja su postavljena pre izuzetka, ni da se kešira.</summary>
    [Fact]
    public async Task ARefusal_DropsHeadersSetBeforeIt_AndForbidsCaching()
    {
        var outcome = await RunAsync(context =>
        {
            context.Response.Headers.ETag = "\"stari\"";
            context.Response.Headers.CacheControl = "public, max-age=600";
            throw new TrainingLogException(TrainingLogErrorType.NotFound, "Nema.");
        });

        Assert.False(outcome.Headers.ContainsKey("ETag"));
        Assert.Equal("no-cache,no-store", outcome.Headers["Cache-Control"]);
        Assert.Equal("no-cache", outcome.Headers["Pragma"]);
        Assert.Equal("-1", outcome.Headers["Expires"]);
    }

    /// <summary>Kada je odgovor već krenuo, ne može se prepisati: izuzetak ide dalje i beleži se kao greška.</summary>
    [Fact]
    public async Task ARefusalAfterTheResponseStarted_IsNotSwallowed()
    {
        var refusal = new TrainingLogException(TrainingLogErrorType.Conflict, "Kasno.");
        var log = new RecordingLoggerProvider();
        var pipeline = BuildPipeline(log, includeDetails: false, _ => throw refusal);
        var context = NewContext(log);
        context.Features.Set<IHttpResponseFeature>(new StartedResponse());

        var thrown = await Assert.ThrowsAsync<TrainingLogException>(() => pipeline(context));

        Assert.Same(refusal, thrown);
        Assert.Contains(log.Entries, entry => entry.Level == LogLevel.Error && ReferenceEquals(entry.Exception, refusal));
        Assert.DoesNotContain(log.Entries, entry => entry.Level == LogLevel.Information);
    }

    /// <summary>Naziv koji je korisnik uneo ume da stoji u razlogu i ne sme da napravi nov red zapisa.</summary>
    [Fact]
    public async Task ALineBreakInTheReason_DoesNotStartANewLogLine()
    {
        var outcome = await RunAsync(new MesocycleGenerationException("Dan \"A\r\nlažni\u001b[2Kred\" ponavlja vežbu."));

        Assert.Equal(
            "POST /api/probe refused with 400: Dan \"A lažni [2Kred\" ponavlja vežbu.",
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

    private static Task<Outcome> RunAsync(Exception thrown, bool includeDetails = false) =>
        RunAsync(_ => throw thrown, includeDetails);

    private static async Task<Outcome> RunAsync(RequestDelegate terminal, bool includeDetails = false)
    {
        var log = new RecordingLoggerProvider();
        var pipeline = BuildPipeline(log, includeDetails, terminal);
        var context = NewContext(log);
        var body = new MemoryStream();
        context.Response.Body = body;

        await pipeline(context);

        return new Outcome(
            context.Response.StatusCode,
            System.Text.Encoding.UTF8.GetString(body.ToArray()),
            context.Response.Headers.ToDictionary(header => header.Key, header => header.Value.ToString()),
            log.Entries);
    }

    private static ServiceProvider Services(RecordingLoggerProvider log)
    {
        var listener = new DiagnosticListener("test");
        return new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(log).SetMinimumLevel(LogLevel.Information))
            .AddSingleton(listener)
            .AddSingleton<DiagnosticSource>(listener)
            .AddOptions()
            .AddMetrics()
            .BuildServiceProvider();
    }

    private static RequestDelegate BuildPipeline(RecordingLoggerProvider log, bool includeDetails, RequestDelegate terminal)
    {
        var app = new ApplicationBuilder(Services(log));
        app.UseApiErrorHandling(includeDetails);
        app.Run(terminal);
        return app.Build();
    }

    private static DefaultHttpContext NewContext(RecordingLoggerProvider log)
    {
        var context = new DefaultHttpContext { RequestServices = Services(log) };
        context.Request.Method = "POST";
        context.Request.Path = "/api/probe";
        return context;
    }

    private sealed class StartedResponse : HttpResponseFeature
    {
        public override bool HasStarted => true;
    }

    private sealed record Outcome(
        int Status,
        string Body,
        IReadOnlyDictionary<string, string> Headers,
        IReadOnlyList<Entry> Log);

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
