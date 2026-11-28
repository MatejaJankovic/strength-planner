using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.API.Security;
using StrengthPlanner.Application.DTOs.Auth;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Application.Security;
using StrengthPlanner.Domain.Enums;
using StrengthPlanner.Infrastructure.Authentication;
using StrengthPlanner.Infrastructure.Identity;
using StrengthPlanner.Infrastructure.Persistence;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// The whole path of an account: <see cref="AuthService"/> with the real Identity user manager, the
/// real token service and the check every request goes through. A sign-in rule that is right in its
/// own class and never called would pass <c>LoginSessionServiceTests</c>.
/// </summary>
public class SignedInAccountTests : IDisposable
{
    private const string Password = AccountHarness.Password;
    private const string NewPassword = AccountHarness.NewPassword;

    // Bez pošte registracija prijavljuje odmah; potvrda adrese ima svoje testove.
    private readonly AccountHarness _app = new(mailEnabled: false);

    public void Dispose() => _app.Dispose();

    private Task<T> InRequest<T>(Func<IServiceProvider, Task<T>> work) => _app.InRequest(work);

    private async Task<AuthResponseDto> Register() => (await _app.Register())!;

    private Task<AuthResponseDto> Login(string password) => _app.Login(password);

    private Task<AuthResponseDto?> Refresh(string refreshToken) => _app.Refresh(refreshToken);

    private Task<bool> IsAccepted(string accessToken) => _app.IsAccepted(accessToken);

    [Fact]
    public async Task RegisteringAndSigningIn_EachOpenASessionTheAccessTokenNames()
    {
        var registered = await Register();
        var loggedIn = await Login(Password);

        Assert.True(await IsAccepted(registered.Token));
        Assert.True(await IsAccepted(loggedIn.Token));
        Assert.NotEmpty(registered.RefreshToken);
        Assert.NotEqual(SessionOf(registered.Token), SessionOf(loggedIn.Token));
    }

    /// <summary>The controller has to be able to show that consent was given, when and to what.</summary>
    [Fact]
    public async Task Registering_RecordsWhenAndToWhichNoticeTheAccountConsented()
    {
        var registered = await Register();

        await using var db = _app.Database.NewContext();
        var account = db.Users.Single(user => user.Id == registered.UserId);
        Assert.Equal(_app.Clock.Now.UtcDateTime, account.PrivacyConsentAtUtc);
        Assert.Equal(PrivacyPolicy.Version, account.PrivacyPolicyVersion);
    }

    /// <summary>The cleaning has to happen where the picture is stored, not only exist.</summary>
    [Fact]
    public async Task AStoredProfilePicture_CarriesNothingAboutTheShot()
    {
        var registered = await Register();
        _app.SignedInAs = registered.UserId;
        var secret = "SECRET-PLACE"u8.ToArray();
        // Start, komentar sa tajnom, zaglavlje skena, podaci, kraj.
        var picture = new byte[] { 0xFF, 0xD8, 0xFF, 0xFE, 0x00, (byte)(secret.Length + 2) }
            .Concat(secret)
            .Concat(new byte[] { 0xFF, 0xDA, 0x00, 0x02, 0x11, 0x22, 0xFF, 0xD9 })
            .ToArray();

        await InRequest(services => services.GetRequiredService<IAuthService>()
            .SetAvatarAsync(registered.UserId, picture));

        await using var db = _app.Database.NewContext();
        var stored = db.Profiles.IgnoreQueryFilters().Single(profile => profile.UserId == registered.UserId);
        Assert.Equal(
            new byte[] { 0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x02, 0x11, 0x22, 0xFF, 0xD9 }, stored.AvatarBytes);
    }

    [Fact]
    public async Task ADamagedProfilePicture_IsRefused_AndNothingIsStored()
    {
        var registered = await Register();
        _app.SignedInAs = registered.UserId;

        await Assert.ThrowsAsync<AuthException>(() => InRequest(services => services
            .GetRequiredService<IAuthService>()
            .SetAvatarAsync(registered.UserId, new byte[] { 0xFF, 0xD8, 0xFF, 0xE1, 0x7F, 0xFF, 0x00 })));

        await using var db = _app.Database.NewContext();
        Assert.Null(db.Profiles.IgnoreQueryFilters().Single(profile => profile.UserId == registered.UserId)
            .AvatarBytes);
    }

    [Fact]
    public async Task ARefresh_GivesAnAccessTokenOfTheSameSession()
    {
        var registered = await Register();

        var refreshed = await Refresh(registered.RefreshToken);

        Assert.NotNull(refreshed);
        Assert.Equal(registered.UserId, refreshed.UserId);
        Assert.NotEqual(registered.RefreshToken, refreshed.RefreshToken);
        Assert.Equal(SessionOf(registered.Token), SessionOf(refreshed.Token));
        Assert.True(await IsAccepted(refreshed.Token));
    }

    [Fact]
    public async Task SigningOut_RefusesTheAccessTokenAtOnce_AndLeavesTheOtherDevice()
    {
        var phone = await Register();
        var computer = await Login(Password);

        await InRequest(async services =>
        {
            await services.GetRequiredService<IAuthService>().LogoutAsync(phone.RefreshToken);
            return true;
        });

        Assert.False(await IsAccepted(phone.Token));
        Assert.Null(await Refresh(phone.RefreshToken));
        Assert.True(await IsAccepted(computer.Token));
    }

    [Fact]
    public async Task ChangingThePassword_SignsOutEveryDeviceAndKeepsThisOne()
    {
        var phone = await Register();
        var computer = await Login(Password);

        var changed = await InRequest(services => services.GetRequiredService<IAuthService>()
            .ChangePasswordAsync(
                phone.UserId,
                new ChangePasswordDto { CurrentPassword = Password, NewPassword = NewPassword }));

        Assert.False(await IsAccepted(phone.Token));
        Assert.False(await IsAccepted(computer.Token));
        Assert.Null(await Refresh(computer.RefreshToken));
        Assert.True(await IsAccepted(changed.Token));
        Assert.NotNull(await Refresh(changed.RefreshToken));
        await using var db = _app.Database.NewContext();
        Assert.Single(db.LoginSessions);
    }

    /// <summary>
    /// Five wrong passwords lock the account against further guessing. Signing out whoever is already
    /// in would let anyone who knows the address throw its owner out.
    /// </summary>
    [Fact]
    public async Task ALockedAccount_StaysSignedInWhereItAlreadyIs()
    {
        var registered = await Register();
        await InRequest(async services =>
        {
            var users = services.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByIdAsync(registered.UserId.ToString());
            await users.SetLockoutEndDateAsync(user!, DateTimeOffset.UtcNow.AddMinutes(5));
            return true;
        });

        Assert.NotNull(await Refresh(registered.RefreshToken));
        Assert.True(await IsAccepted(registered.Token));
    }

    /// <summary>
    /// The stamp can change without the sessions being deleted, for example by a later password
    /// reset. Access tokens issued before must stop working at once, not when they expire.
    /// </summary>
    [Fact]
    public async Task ANewSecurityStamp_RefusesIssuedAccessTokens_WhileTheirSessionStillExists()
    {
        var registered = await Register();

        await InRequest(async services =>
        {
            var users = services.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByIdAsync(registered.UserId.ToString());
            await users.UpdateSecurityStampAsync(user!);
            return true;
        });

        await using (var db = _app.Database.NewContext())
        {
            Assert.Single(db.LoginSessions);
        }

        Assert.False(await IsAccepted(registered.Token));
    }

    /// <summary>Tokens issued before sessions existed name none, and are refused.</summary>
    [Fact]
    public async Task AnAccessTokenWithoutASession_IsRefused()
    {
        var registered = await Register();
        var claims = new JwtSecurityTokenHandler().ReadJwtToken(registered.Token).Claims
            .Where(claim => claim.Type != JwtTokenService.SessionIdClaim);
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));

        var refusal = await InRequest(services => services.GetRequiredService<AccessTokenCheck>()
            .RefusalAsync(principal, CancellationToken.None));

        Assert.NotNull(refusal);
    }

    private static string SessionOf(string accessToken)
    {
        return new JwtSecurityTokenHandler().ReadJwtToken(accessToken).Claims
            .Single(claim => claim.Type == JwtTokenService.SessionIdClaim)
            .Value;
    }
}
