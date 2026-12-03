using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using MailKit.Net.Smtp;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MimeKit;
using StrengthPlanner.API.Controllers;
using StrengthPlanner.Application.DTOs.Auth;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Application.Security;
using StrengthPlanner.Infrastructure.Mail;
using StrengthPlanner.Tests.ServiceHarness;

namespace StrengthPlanner.Tests;

/// <summary>Sending: configuration, limits, delivery and what the endpoints give away.</summary>
public class AccountMailTests
{
    private static MailSettings Smtp(Action<MailSettings>? change = null)
    {
        var settings = new MailSettings
        {
            Host = "mail.example.test",
            User = "user",
            Password = "secret",
            From = "Strength Planner <no-reply@example.test>",
            ProviderName = "Example Mail",
            DataLocation = "EU",
            LinkBaseUrl = "https://app.example.test"
        };
        change?.Invoke(settings);
        return settings;
    }

    [Fact]
    public void NoSettings_MeanNoMail()
    {
        // Compose šalje prazne vrednosti, a uz TLS i adresu linkova.
        var settings = new MailSettings
        {
            Host = "", User = "", Password = "", From = "", ProviderName = "", DataLocation = "",
            LinkBaseUrl = "https://app.example.test"
        };

        Assert.False(settings.Enabled);
        Assert.Equal(MailDelivery.Disabled, settings.Validate(isDevelopment: false));
    }

    [Fact]
    public void CompleteSettings_SendOverSmtp()
    {
        Assert.Equal(MailDelivery.Smtp, Smtp().Validate(isDevelopment: false));
    }

    public static IEnumerable<object[]> HalfSetOrUnsafe()
    {
        static object[] Case(string name, Action<MailSettings> change) => new object[] { name, change };

        yield return Case("no host", settings => settings.Host = "");
        yield return Case("no user", settings => settings.User = "");
        yield return Case("no password", settings => settings.Password = " ");
        yield return Case("no sender", settings => settings.From = "");
        yield return Case("sender is not an address", settings => settings.From = "Strength Planner");
        yield return Case("no service name", settings => settings.ProviderName = "");
        yield return Case("no link address", settings => settings.LinkBaseUrl = "");
        yield return Case("relative link address", settings => settings.LinkBaseUrl = "app.example.test");
        yield return Case("link over http", settings => settings.LinkBaseUrl = "http://app.example.test");
        yield return Case("link with a query", settings => settings.LinkBaseUrl = "https://app.example.test/?a=1");
        yield return Case("link with a fragment", settings => settings.LinkBaseUrl = "https://app.example.test/#a");
        yield return Case("link with a user", settings => settings.LinkBaseUrl = "https://a@app.example.test");
        yield return Case("port", settings => settings.Port = 0);
        yield return Case("implicit TLS port", settings => settings.Port = 465);
        yield return Case("the other implicit TLS port", settings => settings.Port = 2465);
        yield return Case("no data location", settings => settings.DataLocation = "");
        yield return Case("unknown data location", settings => settings.DataLocation = "Irska");
        yield return Case("no daily limit", settings => settings.DailyLimit = 0);
        yield return Case("pickup next to a host", settings => settings.PickupDirectory = "mail");
    }

    [Theory]
    [MemberData(nameof(HalfSetOrUnsafe))]
    public void HalfFilledOrUnsafeSettings_StopTheStart(string name, Action<MailSettings> change)
    {
        var settings = Smtp(change);

        Assert.True(
            Record.Exception(() => settings.Validate(isDevelopment: false)) is InvalidOperationException, name);
    }

    [Theory]
    [InlineData("EU", "EU")]
    [InlineData(" us ", "US")]
    public void TheDataLocation_IsReadWhateverItsCase(string written, string known)
    {
        var settings = Smtp(settings => settings.DataLocation = written);

        Assert.Equal(MailDelivery.Smtp, settings.Validate(isDevelopment: false));
        Assert.Equal(known, settings.KnownDataLocation);
    }

    [Fact]
    public void ADataLocationWithoutAHost_IsHalfASetup()
    {
        var settings = new MailSettings { DataLocation = "US" };

        Assert.Throws<InvalidOperationException>(() => settings.Validate(isDevelopment: false));
    }

    [Fact]
    public void APickupFolder_IsForDevelopmentOnly_AndMayLinkToThisMachine()
    {
        var settings = new MailSettings
        {
            PickupDirectory = "mail", From = "no-reply@example.test", LinkBaseUrl = "http://localhost:4200"
        };

        Assert.Equal(MailDelivery.PickupDirectory, settings.Validate(isDevelopment: true));
        Assert.Throws<InvalidOperationException>(() => settings.Validate(isDevelopment: false));
    }

    [Fact]
    public void TheStartRefusesHalfASetup_AndRunsTheSendingJobsOnlyWithMail()
    {
        static ServiceCollection Register(params (string Key, string Value)[] values)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(values.ToDictionary(pair => $"Mail:{pair.Key}", pair => (string?)pair.Value))
                .Build();
            var services = new ServiceCollection();
            services.AddAccountMail(configuration, isDevelopment: true);
            return services;
        }

        Assert.Throws<InvalidOperationException>(() => Register(("User", "someone")));
        Assert.DoesNotContain(Register(), service => service.ServiceType == typeof(IHostedService));
        var enabled = Register(
            ("PickupDirectory", "mail"), ("From", "a@example.test"), ("LinkBaseUrl", "http://localhost:4200"));
        Assert.Equal(
            new[] { typeof(AccountMailWorker), typeof(UnconfirmedAccountCleanup) },
            enabled.Where(service => service.ServiceType == typeof(IHostedService))
                .Select(service => service.ImplementationType));
    }

    private static bool Send(AccountMailThrottle throttle, Guid account,
        AccountMailKind kind = AccountMailKind.PasswordReset) =>
        throttle.TryAcquire(account, kind, out _) == MailPermit.Granted;

    private static AccountMailThrottle Throttle(
        TimeProvider clock, int dailyLimit = AccountMailPolicy.DefaultMessagesPerDay) =>
        new(clock, Options.Create(new MailSettings { DailyLimit = dailyLimit }));

    [Fact]
    public void TheThrottle_SpacesMessages_AndStopsAtTheHourlyCount()
    {
        var clock = new SettableClock();
        var throttle = Throttle(clock);
        var account = Guid.NewGuid();

        Assert.True(Send(throttle, account));
        Assert.False(Send(throttle, account));
        for (var sent = 1; sent < AccountMailPolicy.MessagesPerAccountPerHour; sent++)
        {
            clock.Now += AccountMailPolicy.CooldownPerAccount;
            Assert.True(Send(throttle, account));
        }

        clock.Now += AccountMailPolicy.CooldownPerAccount;
        Assert.Equal(MailPermit.AccountLimit, throttle.TryAcquire(account, AccountMailKind.PasswordReset, out _));
        // Druga vrsta poruke i drugi nalog imaju svoje brojače.
        Assert.True(Send(throttle, account, AccountMailKind.Confirmation));
        Assert.True(Send(throttle, Guid.NewGuid()));

        clock.Now += TimeSpan.FromHours(1);
        Assert.True(Send(throttle, account));
    }

    /// <summary>
    /// A handful of accounts asking again and again must not leave everyone else without mail: the last
    /// part of the day's allowance goes only to accounts that have had nothing yet.
    /// </summary>
    [Fact]
    public void TheDailyTotal_KeepsAPartForAccountsThatHadNothingYet()
    {
        var clock = new SettableClock();
        var throttle = Throttle(clock);
        var busy = Guid.NewGuid();
        Assert.True(Send(throttle, busy));
        const int limit = AccountMailPolicy.DefaultMessagesPerDay;
        var shared = limit - AccountMailPolicy.DailyReserveForNewRecipients(limit);
        for (var sent = 1; sent < shared; sent++)
            Assert.True(Send(throttle, Guid.NewGuid()));

        clock.Now += AccountMailPolicy.CooldownPerAccount;
        Assert.Equal(MailPermit.DailyLimit, throttle.TryAcquire(busy, AccountMailKind.PasswordReset, out _));
        for (var sent = shared; sent < limit; sent++)
            Assert.True(Send(throttle, Guid.NewGuid()));

        Assert.False(Send(throttle, Guid.NewGuid()));
        clock.Now += TimeSpan.FromDays(1);
        Assert.True(Send(throttle, busy));
    }

    /// <summary>The server sets the day's total below the allowance of the mail service it uses.</summary>
    [Fact]
    public void TheDailyTotal_IsTheOneTheServerSets()
    {
        var clock = new SettableClock();
        var throttle = Throttle(clock, dailyLimit: 8);
        var busy = Guid.NewGuid();
        Assert.True(Send(throttle, busy));
        for (var sent = 1; sent < 6; sent++)
            Assert.True(Send(throttle, Guid.NewGuid()));

        clock.Now += AccountMailPolicy.CooldownPerAccount;
        Assert.False(Send(throttle, busy));
        Assert.True(Send(throttle, Guid.NewGuid()));
        Assert.True(Send(throttle, Guid.NewGuid()));
        Assert.Equal(
            MailPermit.DailyLimit, throttle.TryAcquire(Guid.NewGuid(), AccountMailKind.Confirmation, out _));
    }

    /// <summary>The mail service counts the notices too, so the day's total has to.</summary>
    [Fact]
    public void ANoticeOfAChangedPassword_CountsTowardTheDay()
    {
        var throttle = Throttle(new SettableClock(), dailyLimit: 2);
        Assert.True(Send(throttle, Guid.NewGuid(), AccountMailKind.PasswordChanged));
        Assert.True(Send(throttle, Guid.NewGuid(), AccountMailKind.PasswordChanged));

        Assert.Equal(
            MailPermit.DailyLimit, throttle.TryAcquire(Guid.NewGuid(), AccountMailKind.PasswordReset, out _));
    }

    [Fact]
    public void TheNoticeOfAChangedPassword_IsNeverHeldBack()
    {
        var throttle = Throttle(new SettableClock());
        var account = Guid.NewGuid();
        for (var sent = 0; sent < AccountMailPolicy.DefaultMessagesPerDay; sent++)
            Assert.True(Send(throttle, Guid.NewGuid()));

        Assert.True(Send(throttle, account, AccountMailKind.PasswordChanged));
        Assert.True(Send(throttle, account, AccountMailKind.PasswordChanged));
    }

    [Fact]
    public async Task AFailedDelivery_IsTriedAgain_NeverStopsTheWorker_AndCostsNoAllowance()
    {
        using var app = new AccountHarness();
        await app.Register();
        app.Sender.FailuresLeft = 2;

        Assert.Single(await app.Deliver());
        Assert.Equal(3, app.Sender.Calls);

        app.Clock.Now += AccountMailPolicy.CooldownPerAccount;
        app.Sender.FailuresLeft = 3;
        app.Ask(AccountMailKind.Confirmation);
        Assert.Empty(await app.Deliver());
        Assert.Equal(6, app.Sender.Calls);

        // Bez pomeranja sata: poruka koja nije otišla ne računa se kao poslata.
        app.Ask(AccountMailKind.Confirmation);
        Assert.Single(await app.Deliver());
    }

    [Fact]
    public async Task ARefusalThatIsFinal_IsNotTriedAgain()
    {
        using var app = new AccountHarness();
        await app.Register();
        app.Sender.FailuresLeft = 3;
        app.Sender.Failure = () => new SmtpCommandException(
            SmtpErrorCode.RecipientNotAccepted, SmtpStatusCode.MailboxUnavailable, "No such mailbox.");

        Assert.Empty(await app.Deliver());

        Assert.Equal(1, app.Sender.Calls);
        // Konačno odbijena poruka se računa, pa odmah ponovljen zahtev ne šalje opet na istu adresu.
        app.Ask(AccountMailKind.Confirmation);
        await app.Deliver();
        Assert.Equal(1, app.Sender.Calls);
    }

    [Fact]
    public async Task AMessageThatHangs_DoesNotHoldUpTheNext()
    {
        using var app = new AccountHarness();
        var held = new TaskCompletionSource();
        var reached = new TaskCompletionSource();
        app.Sender.BeforeSend = mail =>
        {
            if (mail.To != "slow@example.test")
                return Task.CompletedTask;

            reached.TrySetResult();
            return held.Task;
        };
        var worker = app.NewWorker();
        await worker.StartAsync(CancellationToken.None);

        await app.Register("slow@example.test");
        // Tek kada prva poruka stoji kod slanja: do tada je njeno sastavljanje koristilo istu bazu u
        // memoriji kao i druga registracija, pa je test povremeno padao.
        await reached.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await app.Register("quick@example.test");
        for (var wait = 0; wait < 200 && app.Sender.Sent.Count == 0; wait++)
            await Task.Delay(25);

        Assert.Equal("quick@example.test", Assert.Single(app.Sender.Sent).To);
        held.SetResult();
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task TheRunningWorker_SendsWhatIsQueued()
    {
        using var app = new AccountHarness();
        var worker = app.NewWorker();
        await worker.StartAsync(CancellationToken.None);

        await app.Register();
        for (var wait = 0; wait < 200 && app.Sender.Sent.Count == 0; wait++)
            await Task.Delay(25);

        await worker.StopAsync(CancellationToken.None);
        Assert.Single(app.Sender.Sent);
    }

    [Fact]
    public void AFullQueue_DropsNewRequests_WithoutBlocking()
    {
        var queue = new AccountMailQueue(Options.Create(Smtp()), NullLogger<AccountMailQueue>.Instance);

        for (var request = 0; request < AccountMailQueue.Capacity + 50; request++)
            queue.Queue(AccountMailKind.PasswordReset, $"{request}@example.test");

        var waiting = 0;
        while (queue.Requests.TryRead(out _))
            waiting++;
        Assert.Equal(AccountMailQueue.Capacity, waiting);
    }

    [Fact]
    public async Task ThePickupFolder_HoldsAReadableMessage()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"mail-{Guid.NewGuid():N}");
        try
        {
            var sender = new PickupDirectoryMailSender(
                Options.Create(Smtp(settings => settings.PickupDirectory = folder)));

            await sender.SendAsync(new OutgoingMail("to@example.test", "Potvrdi email adresu", "Čćžšđ\nlink"));

            var message = await MimeMessage.LoadAsync(Assert.Single(Directory.GetFiles(folder, "*.eml")));
            Assert.Equal("to@example.test", Assert.Single(message.To.Mailboxes).Address);
            Assert.Equal("no-reply@example.test", Assert.Single(message.From.Mailboxes).Address);
            Assert.Equal("Potvrdi email adresu", message.Subject);
            Assert.Contains("Čćžšđ", message.TextBody);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    /// A server that offers no STARTTLS, whether misconfigured or impersonated, must receive neither the
    /// password nor the message.
    /// </summary>
    [Fact]
    public async Task WithoutStartTls_NothingSecretLeaves()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var received = new StringBuilder();
        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            await using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII);
            await using var writer = new StreamWriter(stream, Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };
            await writer.WriteLineAsync("220 plain.example.test ESMTP");
            while (await reader.ReadLineAsync() is { } line)
            {
                received.AppendLine(line);
                var reply = line.Split(' ')[0].ToUpperInvariant() switch
                {
                    "EHLO" => "250-plain.example.test\r\n250 AUTH PLAIN LOGIN",
                    "QUIT" => "221 bye",
                    _ => "250 ok"
                };
                await writer.WriteLineAsync(reply);
            }
        });
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var sender = new SmtpMailSender(Options.Create(Smtp(settings =>
        {
            settings.Host = "127.0.0.1";
            settings.Port = port;
        })));

        await Assert.ThrowsAnyAsync<Exception>(
            () => sender.SendAsync(new OutgoingMail("to@example.test", "s", "body-with-a-link")));
        await server.WaitAsync(TimeSpan.FromSeconds(10));

        var sent = received.ToString();
        Assert.Contains("EHLO", sent);
        Assert.DoesNotContain("AUTH", sent);
        Assert.DoesNotContain("MAIL FROM", sent);
        Assert.DoesNotContain("body-with-a-link", sent);
    }

    private sealed class RecordingMail : IAccountMail
    {
        public bool Enabled { get; init; } = true;

        public List<(AccountMailKind, string)> Queued { get; } = new();

        public void Queue(AccountMailKind kind, string email) => Queued.Add((kind, email));

        public void Queue(AccountMailKind kind, Guid userId, string recipient) => Queued.Add((kind, recipient));
    }

    /// <summary>
    /// The request for a message does no account lookup: its only collaborators are the queue and the
    /// service that follows links, so the answer cannot depend on whether the address has an account.
    /// </summary>
    [Fact]
    public void AskingForAMessage_OnlyQueuesIt()
    {
        var mail = new RecordingMail();
        var controller = new AccountRecoveryController(null!, mail);
        var request = new EmailRequestDto { Email = "anyone@example.test" };

        Assert.IsType<AcceptedResult>(controller.ForgotPassword(request));
        Assert.IsType<AcceptedResult>(controller.ResendConfirmation(request));

        Assert.Equal(
            new[]
            {
                (AccountMailKind.PasswordReset, "anyone@example.test"),
                (AccountMailKind.Confirmation, "anyone@example.test")
            },
            mail.Queued);
        Assert.Equal(
            new[] { typeof(IAccountRecoveryService), typeof(IAccountMail) },
            Assert.Single(typeof(AccountRecoveryController).GetConstructors())
                .GetParameters().Select(parameter => parameter.ParameterType));
    }

    [Fact]
    public void WithoutMail_AskingIsRefused_AndTheOptionsSaySo()
    {
        var mail = new RecordingMail { Enabled = false };
        var controller = new AccountRecoveryController(null!, mail);

        var answer = Assert.IsType<ObjectResult>(
            controller.ForgotPassword(new EmailRequestDto { Email = "anyone@example.test" }));

        Assert.Equal(503, answer.StatusCode);
        Assert.Empty(mail.Queued);
        Assert.False(controller.Options(Microsoft.Extensions.Options.Options.Create(new StrengthPlanner.Infrastructure.Authentication.PasskeySettings())).Value!.EmailEnabled);
    }

    [Theory]
    [InlineData(nameof(AccountRecoveryController.ForgotPassword), "recovery")]
    [InlineData(nameof(AccountRecoveryController.ResendConfirmation), "recovery")]
    [InlineData(nameof(AccountRecoveryController.ResetPassword), "auth")]
    [InlineData(nameof(AccountRecoveryController.ConfirmEmail), "auth")]
    public void TheEndpoints_AreAnonymousAndRateLimited(string action, string policy)
    {
        Assert.NotNull(typeof(AccountRecoveryController).GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Equal(
            policy,
            typeof(AccountRecoveryController).GetMethod(action)!
                .GetCustomAttribute<EnableRateLimitingAttribute>()?.PolicyName);
    }
}
