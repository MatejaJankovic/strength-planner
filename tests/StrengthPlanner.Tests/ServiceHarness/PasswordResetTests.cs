using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using StrengthPlanner.Application.DTOs.Auth;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Infrastructure.Identity;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>A forgotten password, from the request for a link to the signed-out old devices.</summary>
public class PasswordResetTests : IDisposable
{
    private readonly AccountHarness _app = new();

    public void Dispose() => _app.Dispose();

    /// <summary>An account that confirmed its address and is signed in.</summary>
    private async Task<AuthResponseDto> ConfirmedAccount(AccountHarness? app = null)
    {
        app ??= _app;
        await app.Register();
        var (userId, token) = AccountHarness.LinkIn((await app.Deliver())[0], "confirm-email");
        await app.InRequest(services => services.GetRequiredService<IAccountRecoveryService>()
            .ConfirmEmailAsync(new ConfirmEmailDto { UserId = userId, Token = token }));
        return await app.Login();
    }

    private async Task<(string UserId, string Token)> ResetLink(AccountHarness? app = null)
    {
        app ??= _app;
        app.Ask(AccountMailKind.PasswordReset);
        return AccountHarness.LinkIn(Assert.Single(await app.Deliver()), "reset-password");
    }

    private Task Reset(string userId, string token, string password = AccountHarness.NewPassword,
        AccountHarness? app = null) => (app ?? _app).InRequest(services =>
        services.GetRequiredService<IAccountRecoveryService>()
            .ResetPasswordAsync(new ResetPasswordDto { UserId = userId, Token = token, NewPassword = password }));

    [Fact]
    public async Task AnUnknownAddress_GetsNoMessage()
    {
        await ConfirmedAccount();

        _app.Ask(AccountMailKind.PasswordReset, "nobody@example.test");

        Assert.Empty(await _app.Deliver());
    }

    [Fact]
    public async Task TheLink_SetsTheNewPassword_AndSignsOutEveryDevice()
    {
        var signedIn = await ConfirmedAccount();
        var (userId, token) = await ResetLink();

        await Reset(userId, token);

        await Assert.ThrowsAsync<AuthException>(() => _app.Login());
        Assert.NotEmpty((await _app.Login(AccountHarness.NewPassword)).Token);
        Assert.False(await _app.IsAccepted(signedIn.Token));
        Assert.Null(await _app.Refresh(signedIn.RefreshToken));
    }

    [Fact]
    public async Task ASetPassword_IsAnnouncedToTheOwner()
    {
        await ConfirmedAccount();
        var (userId, token) = await ResetLink();

        await Reset(userId, token);

        var notice = Assert.Single(await _app.Deliver());
        Assert.Equal(AccountHarness.Email, notice.To);
        Assert.DoesNotContain("token=", notice.Body);
        Assert.DoesNotContain(AccountHarness.NewPassword, notice.Body);
    }

    [Fact]
    public async Task ALink_WorksOnce()
    {
        await ConfirmedAccount();
        var (userId, token) = await ResetLink();
        await Reset(userId, token);

        var refusal = await Assert.ThrowsAsync<AuthException>(() => Reset(userId, token, "a-third-password-here"));

        Assert.Equal(new[] { "Link nije ispravan ili je istekao. Zatraži novu poruku." }, refusal.Errors);
        Assert.NotEmpty((await _app.Login(AccountHarness.NewPassword)).Token);
    }

    [Fact]
    public async Task ChangingThePassword_KillsAnOutstandingLink()
    {
        var signedIn = await ConfirmedAccount();
        var (userId, token) = await ResetLink();
        await _app.InRequest(services => services.GetRequiredService<IAuthService>().ChangePasswordAsync(
            signedIn.UserId,
            new ChangePasswordDto { CurrentPassword = AccountHarness.Password, NewPassword = "changed-in-the-app-now" }));

        await Assert.ThrowsAsync<AuthException>(() => Reset(userId, token));
    }

    [Fact]
    public async Task AnExpiredLink_IsRefused()
    {
        using var app = new AccountHarness(configure: services =>
            services.Configure<PasswordResetTokenOptions>(options => options.TokenLifespan = TimeSpan.FromMinutes(-1)));
        await ConfirmedAccount(app);
        var (userId, token) = await ResetLink(app);

        await Assert.ThrowsAsync<AuthException>(() => Reset(userId, token, app: app));
    }

    /// <summary>A confirmation link lives a day; it must not set a password.</summary>
    [Fact]
    public async Task AConfirmationLink_CannotSetAPassword()
    {
        await _app.Register();
        var (userId, token) = AccountHarness.LinkIn((await _app.Deliver())[0], "confirm-email");

        await Assert.ThrowsAsync<AuthException>(() => Reset(userId, token));
    }

    [Fact]
    public async Task ARefusedPassword_LeavesTheLinkUsable()
    {
        await ConfirmedAccount();
        var (userId, token) = await ResetLink();

        var refusal = await Assert.ThrowsAsync<AuthException>(() => Reset(userId, token, "short"));
        Assert.DoesNotContain("Link nije ispravan ili je istekao. Zatraži novu poruku.", refusal.Errors);

        await Reset(userId, token);
        Assert.NotEmpty((await _app.Login(AccountHarness.NewPassword)).Token);
    }

    /// <summary>Five wrong guesses by anyone must not keep the owner out after a reset.</summary>
    [Fact]
    public async Task ALockedAccount_CanResetAndSignInAtOnce()
    {
        await ConfirmedAccount();
        for (var attempt = 0; attempt < 5; attempt++)
            await Assert.ThrowsAsync<AuthException>(() => _app.Login("not-the-password-of-it"));
        await Assert.ThrowsAsync<AuthException>(() => _app.Login());

        var (userId, token) = await ResetLink();
        await Reset(userId, token);

        Assert.NotEmpty((await _app.Login(AccountHarness.NewPassword)).Token);
    }

    /// <summary>The link arrived by mail, which proves the address as a confirmation link would.</summary>
    [Fact]
    public async Task AReset_ConfirmsAnUnconfirmedAddress()
    {
        await _app.Register();
        await _app.Deliver();
        var (userId, token) = await ResetLink();

        await Reset(userId, token);

        Assert.NotEmpty((await _app.Login(AccountHarness.NewPassword)).Token);
    }

    /// <summary>
    /// The application's own registration, not the harness's, has to carry the token providers: without
    /// them the first reset request on a server would fail.
    /// </summary>
    [Fact]
    public async Task TheApplicationsIdentity_CanIssueBothTokens()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => _app.Database.NewContext());
        services.AddDataProtection();
        services.AddAccountIdentity();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { Id = Guid.NewGuid(), SecurityStamp = Guid.NewGuid().ToString() };

        Assert.NotEmpty(await users.GeneratePasswordResetTokenAsync(user));
        Assert.NotEmpty(await users.GenerateEmailConfirmationTokenAsync(user));
    }
}
