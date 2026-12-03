using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using StrengthPlanner.API.Security;
using StrengthPlanner.Application.DTOs.Auth;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Authentication;
using StrengthPlanner.Infrastructure.Identity;
using StrengthPlanner.Infrastructure.Mail;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// The account services as the application wires them: the same Identity configuration, the real token
/// providers, queue, composer and worker. Only delivery is replaced, by a list of what would be sent.
///
/// The database context belongs to an unrelated account, as in a background job, so a query that
/// forgets whose rows it wants finds none.
/// </summary>
internal sealed class AccountHarness : IDisposable
{
    public const string Email = "lifter@example.test";
    public const string Password = "a-password-for-this-test";
    public const string NewPassword = "another-password-for-this-test";
    public const string BaseUrl = "https://app.example.test";

    private readonly ServiceProvider _provider;

    public AccountHarness(bool mailEnabled = true, Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => Database.NewContextFor(SignedInAs ?? Guid.NewGuid(), Interceptors.ToArray()));
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        services.AddAccountIdentity();
        services.Configure<JwtSettings>(settings =>
        {
            settings.Issuer = "tests";
            settings.Audience = "tests";
            settings.Key = new string('k', 48);
        });
        services.Configure<MailSettings>(settings =>
        {
            if (!mailEnabled)
                return;

            settings.Host = "mail.example.test";
            settings.From = "Strength Planner <no-reply@example.test>";
            // Kosa crta na kraju ne sme da se udvoji u linku.
            settings.LinkBaseUrl = BaseUrl + "/";
        });
        services.AddSingleton<TimeProvider>(Clock);
        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddScoped<ILoginSessionService, LoginSessionService>();
        services.AddSingleton<PasswordGuessLimiter>();
        services.AddSingleton<IClientAddress>(ClientAddress);
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAccountRecoveryService, AccountRecoveryService>();
        services.AddScoped<AccountEraser>();
        services.AddScoped<AccessTokenCheck>();
        services.AddSingleton<AccountMailQueue>();
        services.AddSingleton<IAccountMail>(provider => provider.GetRequiredService<AccountMailQueue>());
        services.AddSingleton<AccountMailThrottle>();
        services.AddScoped<AccountMailComposer>();
        services.AddSingleton<IMailSender>(Sender);
        services.AddSingleton<IHttpContextAccessor>(new FixedHttpContext());
        services.Configure<PasskeySettings>(settings =>
        {
            settings.ServerDomain = "app.example.test";
            settings.Origins = [BaseUrl];
        });
        services.AddSingleton<PasskeyChallengeStore>();
        services.AddScoped<IPasskeyService, PasskeyService>();
        configure?.Invoke(services);
        _provider = services.BuildServiceProvider();
    }

    public SqliteDatabase Database { get; } = new();

    /// <summary>Interceptors for every context made from now on, for a test that watches what is sent to the database.</summary>
    public List<Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor> Interceptors { get; } = new();

    /// <summary>The account later requests are signed in as; none, as in a background job, while null.</summary>
    public Guid? SignedInAs { get; set; }

    public SettableClock Clock { get; } = new();

    /// <summary>The address later requests come from; set it to sign in from somewhere else.</summary>
    public FakeClientAddress ClientAddress { get; } = new();

    /// <summary>Turns mail off or on again, as editing the server's settings and restarting would.</summary>
    public bool MailEnabled
    {
        set => _provider.GetRequiredService<IOptions<MailSettings>>().Value.Host =
            value ? "mail.example.test" : null;
    }

    public RecordingMailSender Sender { get; } = new();

    public IServiceProvider Services => _provider;

    public void Dispose()
    {
        _provider.Dispose();
        Database.Dispose();
    }

    /// <summary>One request: its own scope and its own context, as in the running application.</summary>
    public async Task<T> InRequest<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = _provider.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    public Task InRequest(Func<IServiceProvider, Task> work) => InRequest(async services =>
    {
        await work(services);
        return true;
    });

    public Task<AuthResponseDto?> Register(string email = Email, string password = Password) => InRequest(services =>
        services.GetRequiredService<IAuthService>().RegisterAsync(new RegisterDto
        {
            Email = email,
            Password = password,
            DisplayName = "Lifter Display Name",
            Age = 30,
            BodyweightKg = 80,
            ExperienceLevel = ExperienceLevel.Intermediate,
            PrivacyConsent = true
        }));

    public Task<AuthResponseDto> Login(string password = Password, string email = Email) => InRequest(services =>
        services.GetRequiredService<IAuthService>().LoginAsync(new LoginDto { Email = email, Password = password }));

    public Task<AuthResponseDto?> Refresh(string refreshToken) => InRequest(services =>
        services.GetRequiredService<IAuthService>().RefreshAsync(refreshToken));

    public Task<bool> IsAccepted(string accessToken) => InRequest(async services =>
    {
        var claims = new JwtSecurityTokenHandler().ReadJwtToken(accessToken).Claims;
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        return await services.GetRequiredService<AccessTokenCheck>()
            .RefusalAsync(principal, CancellationToken.None) is null;
    });

    public void Ask(AccountMailKind kind, string email = Email) =>
        _provider.GetRequiredService<IAccountMail>().Queue(kind, email);

    public AccountMailWorker NewWorker() => new(
        _provider.GetRequiredService<AccountMailQueue>(),
        _provider.GetRequiredService<IServiceScopeFactory>(),
        Microsoft.Extensions.Logging.Abstractions.NullLogger<AccountMailWorker>.Instance)
    {
        RetryDelay = TimeSpan.Zero
    };

    /// <summary>Runs the worker over everything queued and returns what it sent.</summary>
    public async Task<IReadOnlyList<OutgoingMail>> Deliver()
    {
        var worker = NewWorker();
        var queue = _provider.GetRequiredService<AccountMailQueue>();
        var before = Sender.Sent.Count;

        while (queue.Requests.TryRead(out var request))
            await worker.HandleAsync(request, CancellationToken.None);

        return Sender.Sent.Skip(before).ToList();
    }

    public UnconfirmedAccountCleanup NewCleanup() => new(
        _provider.GetRequiredService<IServiceScopeFactory>(),
        Clock,
        _provider.GetRequiredService<IOptions<MailSettings>>(),
        Microsoft.Extensions.Logging.Abstractions.NullLogger<UnconfirmedAccountCleanup>.Instance);

    /// <summary>The user id and token a link in a message carries, as text, as the client sends them.</summary>
    public static (string UserId, string Token) LinkIn(OutgoingMail mail, string page)
    {
        var link = Regex.Match(
            mail.Body,
            $@"^{Regex.Escape(BaseUrl)}/{page}#uid=(?<uid>[0-9a-f]{{32}})&token=(?<token>[A-Za-z0-9_-]+)$",
            RegexOptions.Multiline);
        Assert.True(link.Success, $"No {page} link in:\n{mail.Body}");

        return (link.Groups["uid"].Value, link.Groups["token"].Value);
    }
}

/// <summary>The request a passkey service reads; the handler checks the address from configuration, not from it.</summary>
internal sealed class FixedHttpContext : IHttpContextAccessor
{
    public HttpContext? HttpContext { get; set; } = new DefaultHttpContext();
}

internal sealed class FakeClientAddress : IClientAddress
{
    public string? Value { get; set; } = "203.0.113.10";
}

internal sealed class SettableClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;
}

internal sealed class RecordingMailSender : IMailSender
{
    public List<OutgoingMail> Sent { get; } = new();

    /// <summary>What a failing call throws; an unreachable service unless a test says otherwise.</summary>
    public Func<Exception> Failure { get; set; } = () => new IOException("The mail service could not be reached.");

    /// <summary>Runs before a message is accepted, to hold one back.</summary>
    public Func<OutgoingMail, Task>? BeforeSend { get; set; }

    /// <summary>How many of the next calls fail, as an unreachable mail service would.</summary>
    public int FailuresLeft { get; set; }

    public int Calls { get; private set; }

    public async Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (BeforeSend is not null)
            await BeforeSend(mail);

        if (FailuresLeft > 0)
        {
            FailuresLeft--;
            throw Failure();
        }

        lock (Sent)
        {
            Sent.Add(mail);
        }
    }
}
