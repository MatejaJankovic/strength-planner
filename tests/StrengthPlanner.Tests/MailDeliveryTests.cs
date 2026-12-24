using System.Net;
using System.Net.Sockets;
using System.Text;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Application.Security;
using StrengthPlanner.Infrastructure.Mail;
using StrengthPlanner.Tests.ServiceHarness;
using StrengthPlanner.Tests.Testing;

namespace StrengthPlanner.Tests;

/// <summary>
/// What meets a real mail service: the SMTP exchange itself, what the operator can learn when it fails,
/// and the command that tries the settings.
/// </summary>
public class MailDeliveryTests
{
    private const string LongLink =
        "https://app.example.test/reset-password#uid=0123456789abcdef0123456789abcdef&token="
        + "CfDJ8AbCdEfGhIjKlMnOpQrStUvWxYz0123456789AbCdEfGhIjKlMnOpQrStUvWxYz0123456789AbCdEfGhIjKlMnOpQr"
        + "StUvWxYz0123456789AbCdEfGhIjKlMnOpQrStUvWxYz0123456789AbCdEfGhIjKlMnOpQrStUvWxYz_-0123456789";

    private static readonly OutgoingMail Mail = new(
        "to@example.test", "Nova lozinka", $"Zdravo,\n\nPostavi je (važi 1 sat):\n\n{LongLink}\n\n.\n");

    // Adresa, a ne „localhost“: ime se prvo razreši na ::1, a lažni serveri slušaju na 127.0.0.1.
    private static MailSettings Settings(int port) => new()
    {
        Host = "127.0.0.1",
        Port = port,
        User = "resend",
        Password = "a-secret-key",
        From = "Strength Planner <no-reply@mail.example.test>",
        ProviderName = "Example Mail",
        DataLocation = "EU",
        LinkBaseUrl = "https://app.example.test"
    };

    private static SmtpMailSender Sender(FakeSmtpServer server) => new(Options.Create(Settings(server.Port)))
    {
        Timeout = SmtpAttempts.AttemptTimeout,
        PrepareClient = client => client.ServerCertificateValidationCallback = (_, _, _, _) => true
    };

    private static MimeMessage Parse(string data) =>
        MimeMessage.Load(new MemoryStream(Encoding.ASCII.GetBytes(data)));

    /// <summary>
    /// The link is far longer than a mail line may be, so it is encoded for the way. What the reader gets
    /// must still be the link, in one piece.
    /// </summary>
    [Fact]
    public async Task OverSmtp_TheMessageArrivesEncrypted_WithTheLinkInOnePiece()
    {
        using var run = await SmtpAttempts.RunAsync(() => new FakeSmtpServer(), server => Sender(server).SendAsync(Mail));
        run.ThrowIfFailed();
        var server = run.Server;
        await run.Serving.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.StartsWith("AUTH", server.EncryptedCommands.Single(line => line.StartsWith("AUTH")));
        Assert.Contains(server.EncryptedCommands, line => line.StartsWith("MAIL FROM:<no-reply@mail.example.test>"));
        Assert.All(server.Data!.Split("\r\n"), line => Assert.True(line.Length <= 998, "A line is too long."));

        var message = Parse(server.Data!);
        Assert.Contains(LongLink, message.TextBody!.ReplaceLineEndings("\n").Split('\n'));
        Assert.Contains("važi 1 sat", message.TextBody);
        Assert.Equal("Nova lozinka", message.Subject);
        Assert.Null(message.HtmlBody);
        Assert.EndsWith("@mail.example.test", message.MessageId);
        Assert.Equal("auto-generated", message.Headers[HeaderId.AutoSubmitted]);
    }

    /// <summary>
    /// A message the server accepted was sent; reporting it as failed would send it again. MailKit gives
    /// this on its own, and the test holds it to that.
    /// </summary>
    [Fact]
    public async Task AServerThatHangsUpAfterAccepting_DoesNotMakeTheMessageFail()
    {
        using var run = await SmtpAttempts.RunAsync(
            () => new FakeSmtpServer { HangUpOnQuit = true }, server => Sender(server).SendAsync(Mail));
        run.ThrowIfFailed();
        await run.Serving.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.NotNull(run.Server.Data);
    }

    [Fact]
    public async Task ARefusedSender_ReachesTheCallerWithItsCode()
    {
        using var run = await SmtpAttempts.RunAsync(
            () => new FakeSmtpServer { MailFromReply = "550 domain is not verified" },
            server => Sender(server).SendAsync(Mail));
        // The failure first: if the send never reached the server, waiting for the server would hide it.
        var refusal = Assert.IsType<SmtpCommandException>(run.Failure);
        await run.Serving.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(SmtpErrorCode.SenderNotAccepted, refusal.ErrorCode);
        Assert.Null(run.Server.Data);
    }

    /// <summary>
    /// One of four senders must not stay with a server that stops answering, before the connection is
    /// encrypted or after.
    /// </summary>
    [Theory]
    [InlineData("EHLO")]
    [InlineData("AUTH")]
    [InlineData("MAIL")]
    public async Task AServerThatStopsAnswering_IsGivenUpOn(string silentOn)
    {
        using var server = new FakeSmtpServer { SilentOn = silentOn };
        var serving = server.ServeAsync();
        var sender = Sender(server);
        sender.Timeout = TimeSpan.FromSeconds(1);

        var sending = sender.SendAsync(Mail);

        Assert.Same(sending, await Task.WhenAny(sending, Task.Delay(TimeSpan.FromSeconds(15))));
        await Assert.ThrowsAnyAsync<Exception>(() => sending);
        await serving.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Null(server.Data);
    }

    /// <summary>
    /// The fake server itself: a client that gives up may reset the connection instead of closing it, and that is an
    /// answer the test above waits for, not a failure of the server.
    /// </summary>
    [Fact]
    public async Task TheSilentServer_AcceptsAResetConnection()
    {
        using var server = new FakeSmtpServer { SilentOn = "EHLO" };
        var serving = server.ServeAsync();

        // A bare socket: TcpClient shuts the connection down first, which the server reads as a clean end.
        using (var client = new Socket(SocketType.Stream, ProtocolType.Tcp))
        {
            await client.ConnectAsync(IPAddress.Loopback, server.Port);
            Assert.True(await client.ReceiveAsync(new byte[64]) > 0);
            await client.SendAsync("EHLO test\r\n"u8.ToArray());

            // A reset throws away what the server has not read yet, so the command has to arrive first.
            for (var attempt = 0; attempt < 500 && !server.Describe(serving).Contains("EHLO"); attempt++)
            {
                await Task.Delay(10);
            }

            // Zero linger turns the close into a reset.
            client.LingerState = new LingerOption(enable: true, seconds: 0);
        }

        await serving.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private sealed class RecordingLogger : ILogger<AccountMailWorker>
    {
        public List<string> Lines { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            lock (Lines)
            {
                Lines.Add($"{logLevel}: {formatter(state, exception)}{exception}");
            }
        }
    }

    private static async Task<RecordingLogger> DeliverWithLog(AccountHarness app)
    {
        var logger = new RecordingLogger();
        var worker = new AccountMailWorker(
            app.Services.GetRequiredService<AccountMailQueue>(),
            app.Services.GetRequiredService<IServiceScopeFactory>(),
            logger)
        {
            RetryDelay = TimeSpan.Zero
        };

        var queue = app.Services.GetRequiredService<AccountMailQueue>();
        while (queue.Requests.TryRead(out var request))
            await worker.HandleAsync(request, CancellationToken.None);

        return logger;
    }

    /// <summary>
    /// The operator has to tell a refused sender from a refused recipient or a spent quota, and the log
    /// must still say nothing about who the message was for.
    /// </summary>
    [Fact]
    public async Task ARefusal_IsLoggedWithTheServersCodes_AndWithoutTheAddressOrTheServersText()
    {
        using var app = new AccountHarness();
        await app.Register();
        app.Sender.FailuresLeft = 1;
        app.Sender.Failure = () => new SmtpCommandException(
            SmtpErrorCode.RecipientNotAccepted, SmtpStatusCode.MailboxUnavailable,
            $"No mailbox for {AccountHarness.Email}.");

        var log = await DeliverWithLog(app);

        var line = Assert.Single(log.Lines);
        Assert.StartsWith("Error:", line);
        Assert.Contains("550 RecipientNotAccepted", line);
        Assert.DoesNotContain(AccountHarness.Email, line);
        Assert.DoesNotContain("No mailbox", line);
    }

    [Fact]
    public async Task ASentMessage_IsLogged_WithoutTheAddress()
    {
        using var app = new AccountHarness();
        await app.Register();

        var line = Assert.Single((await DeliverWithLog(app)).Lines);

        Assert.Equal("Information: A Confirmation message was handed to the mail service.", line);
    }

    /// <summary>
    /// A refused sender is a wrong setting. Once it is corrected, the lifter who asked must not still be
    /// waiting out the limit on their own account.
    /// </summary>
    [Fact]
    public async Task ARefusedSender_CostsNoAllowance()
    {
        using var app = new AccountHarness();
        await app.Register();
        app.Sender.FailuresLeft = 1;
        app.Sender.Failure = () => new SmtpCommandException(
            SmtpErrorCode.SenderNotAccepted, SmtpStatusCode.MailboxUnavailable, "Domain is not verified.");
        Assert.Empty(await app.Deliver());

        app.Ask(AccountMailKind.Confirmation);

        Assert.Single(await app.Deliver());
    }

    private static async Task<(int Code, string Output)> Command(
        IReadOnlyList<string> arguments, params (string Key, string Value)[] values)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values.ToDictionary(pair => $"Mail:{pair.Key}", pair => (string?)pair.Value))
            .Build();
        var output = new StringWriter();
        var code = await MailTestCommand.RunAsync(arguments, configuration, isDevelopment: true, output);

        return (code, output.ToString());
    }

    [Fact]
    public void TheTestCommand_IsRecognisedOnlyByItsName()
    {
        Assert.True(MailTestCommand.Matches(new[] { "send-test-mail", "a@example.test" }));
        Assert.False(MailTestCommand.Matches(Array.Empty<string>()));
        Assert.False(MailTestCommand.Matches(new[] { "--urls", "http://localhost:5241" }));
    }

    [Theory]
    [InlineData("send-test-mail")]
    [InlineData("send-test-mail", "not-an-address")]
    [InlineData("send-test-mail", "a@example.test", "b@example.test")]
    public async Task TheTestCommand_ExplainsHowItIsUsed(params string[] arguments)
    {
        var (code, output) = await Command(arguments);

        Assert.Equal(MailTestCommand.WrongUsage, code);
        Assert.Contains("send-test-mail <email adresa>", output);
    }

    [Fact]
    public async Task TheTestCommand_SaysThatMailIsOff()
    {
        var (code, output) = await Command(new[] { "send-test-mail", "to@example.test" });

        Assert.Equal(MailTestCommand.NotSent, code);
        Assert.Contains("isključena", output);
    }

    [Fact]
    public async Task TheTestCommand_NamesTheMissingSetting()
    {
        var (code, output) = await Command(
            new[] { "send-test-mail", "to@example.test" }, ("Host", "localhost"), ("User", "resend"));

        Assert.Equal(MailTestCommand.NotSent, code);
        Assert.Contains("Mail:Password", output);
    }

    [Fact]
    public async Task TheTestCommand_SendsALinkTheOperatorCanCompare()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"mail-{Guid.NewGuid():N}");
        try
        {
            var (code, _) = await Command(
                new[] { "send-test-mail", "to@example.test" },
                ("PickupDirectory", folder), ("From", "a@example.test"), ("LinkBaseUrl", "http://localhost:4200/"));

            Assert.Equal(MailTestCommand.Sent, code);
            var message = await MimeMessage.LoadAsync(Assert.Single(Directory.GetFiles(folder, "*.eml")));
            Assert.Equal("to@example.test", Assert.Single(message.To.Mailboxes).Address);
            Assert.Contains("http://localhost:4200/privacy#provera=ceo-link", message.TextBody);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>The server here offers no STARTTLS; the command reports it and never prints the password.</summary>
    [Fact]
    public async Task TheTestCommand_ReportsAFailure_WithoutThePassword()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var closing = Task.Run(async () => (await listener.AcceptTcpClientAsync()).Dispose());

        var (code, output) = await Command(
            new[] { "send-test-mail", "to@example.test" },
            ("Host", "127.0.0.1"), ("Port", ((IPEndPoint)listener.LocalEndpoint).Port.ToString()),
            ("User", "resend"), ("Password", "a-secret-key"), ("From", "a@example.test"),
            ("ProviderName", "Example Mail"), ("DataLocation", "US"), ("LinkBaseUrl", "https://app.example.test"));

        Assert.Equal(MailTestCommand.NotSent, code);
        Assert.Contains("Poruka nije poslata:", output);
        Assert.DoesNotContain("a-secret-key", output);
        // Posle provera, i sa rokom: da se naredba nije ni spojila, test bi inače čekao zauvek.
        await closing.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void TheDescriptionForTheLog_CarriesNoCredentials()
    {
        var description = Settings(587).Describe();

        Assert.Contains("127.0.0.1:587", description);
        Assert.Contains($"{AccountMailPolicy.DefaultMessagesPerDay} poruka dnevno", description);
        Assert.DoesNotContain("a-secret-key", description);
        Assert.DoesNotContain("resend", description);
        Assert.Contains("isključena", new MailSettings().Describe());
    }
}
