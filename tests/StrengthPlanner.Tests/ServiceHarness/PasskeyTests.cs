using System.Data.Common;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using StrengthPlanner.API.Controllers;
using StrengthPlanner.Application.DTOs.Auth;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Application.Security;
using StrengthPlanner.Infrastructure.Authentication;
using StrengthPlanner.Infrastructure.Identity;
using StrengthPlanner.Infrastructure.Persistence;
using StrengthPlanner.Tests.Testing;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// Sign-in with a passkey, against Identity's real handler and the real account services, with a device written to
/// the WebAuthn format (<see cref="SoftAuthenticator"/>). What a real browser or phone sends is not covered here.
/// </summary>
public class PasskeyTests : IDisposable
{
    private const string Origin = AccountHarness.BaseUrl;

    private readonly AccountHarness _app = new();
    private readonly SoftAuthenticator _device = new();

    public void Dispose()
    {
        _device.Dispose();
        _app.Dispose();
    }

    private static SoftAuthenticator.Answer Honest => new() { Origin = Origin };

    private async Task<Guid> Account(AccountHarness? app = null, string email = AccountHarness.Email)
    {
        app ??= _app;
        await app.Register(email);
        var (userId, token) = AccountHarness.LinkIn((await app.Deliver())[0], "confirm-email");
        await app.InRequest(services => services.GetRequiredService<IAccountRecoveryService>()
            .ConfirmEmailAsync(new ConfirmEmailDto { UserId = userId, Token = token, Password = AccountHarness.Password }));
        return (await app.Login(email: email)).UserId;
    }

    private Task<T> AsSignedIn<T>(Guid userId, Func<IPasskeyService, Task<T>> work)
    {
        _app.SignedInAs = userId;
        return _app.InRequest(services => work(services.GetRequiredService<IPasskeyService>()));
    }

    private Task<PasskeyOptionsDto> CreationOptions(Guid userId, string password = AccountHarness.Password) =>
        AsSignedIn(userId, passkeys => passkeys.CreationOptionsAsync(userId, new PasskeyCreationRequestDto { CurrentPassword = password }));

    private Task<PasskeyDto> Create(Guid userId, PasskeyOptionsDto options, string credential, string? name = "Telefon") =>
        AsSignedIn(userId, passkeys => passkeys.CreateAsync(userId,
            new NewPasskeyDto { RequestId = options.RequestId, CredentialJson = credential, Name = name }));

    private async Task<PasskeyDto> Add(Guid userId, SoftAuthenticator? device = null, string? name = "Telefon")
    {
        var options = await CreationOptions(userId);
        return await Create(userId, options, (device ?? _device).Create(options.OptionsJson, Honest), name);
    }

    private Task<PasskeyOptionsDto> SignInOptions()
    {
        _app.SignedInAs = null;
        return _app.InRequest(services => services.GetRequiredService<IPasskeyService>().SignInOptionsAsync());
    }

    private Task<AuthResponseDto> Answer(string requestId, string credential)
    {
        _app.SignedInAs = null;
        return _app.InRequest(services => services.GetRequiredService<IPasskeyService>()
            .SignInAsync(new PasskeyAnswerDto { RequestId = requestId, CredentialJson = credential }));
    }

    private async Task<AuthResponseDto> SignIn(SoftAuthenticator.Answer? answer = null, SoftAuthenticator? device = null)
    {
        var options = await SignInOptions();
        return await Answer(options.RequestId, (device ?? _device).SignIn(options.OptionsJson, answer ?? Honest));
    }

    private async Task<int> PasskeyCount(Guid userId)
    {
        await using var db = _app.Database.NewContext();
        return await db.Set<IdentityUserPasskey<Guid>>().CountAsync(passkey => passkey.UserId == userId);
    }

    private static async Task Refused(Func<Task> attempt, string message = PasskeyService.SignInRefused)
    {
        var refusal = await Assert.ThrowsAsync<AuthException>(attempt);
        Assert.Equal(message, refusal.Errors.Single());
    }

    [Fact]
    public async Task APasskey_IsAdded_ListedByItsName_AndSignsTheAccountIn()
    {
        var userId = await Account();

        var added = await Add(userId, name: "  Moj telefon  ");
        var listed = await AsSignedIn(userId, passkeys => passkeys.ListAsync(userId));
        _device.Counter = 1;
        var signedIn = await SignIn();

        Assert.Equal("Moj telefon", added.Name);
        Assert.Equal(added.Id, Assert.Single(listed).Id);
        Assert.Equal(userId, signedIn.UserId);
        Assert.True(await _app.IsAccepted(signedIn.Token));
        Assert.NotNull(await _app.Refresh(signedIn.RefreshToken));
    }

    [Fact]
    public async Task TheCounter_IsKept_SoACopiedPasskeyThatFallsBehind_IsRefused()
    {
        var userId = await Account();
        await Add(userId);
        _device.Counter = 5;
        await SignIn();

        _device.Counter = 4;
        await Refused(() => SignIn());

        _device.Counter = 6;
        await SignIn();
    }

    [Fact]
    public async Task ADeviceWithoutAName_IsCalledByTheDefault()
    {
        var userId = await Account();

        var added = await Add(userId, name: "   ");

        Assert.Equal(PasskeyPolicy.DefaultName, added.Name);
    }

    [Theory]
    [InlineData("origin")]
    [InlineData("crossOrigin")]
    [InlineData("rpId")]
    [InlineData("notVerified")]
    [InlineData("notPresent")]
    [InlineData("signature")]
    [InlineData("challenge")]
    [InlineData("type")]
    public async Task AWrongAnswer_DoesNotSignIn(string wrong)
    {
        var userId = await Account();
        await Add(userId);
        using var otherKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var answer = wrong switch
        {
            "origin" => Honest with { Origin = "https://evil.example.test" },
            "crossOrigin" => Honest with { CrossOrigin = true },
            "rpId" => Honest with { RpId = "evil.example.test" },
            "notVerified" => Honest with { Flags = SoftAuthenticator.UserPresent },
            "notPresent" => Honest with { Flags = SoftAuthenticator.UserVerified },
            "signature" => Honest with { SigningKey = otherKey },
            "challenge" => Honest with { Challenge = "c29tZXRoaW5nLWVsc2U" },
            _ => Honest with { Type = "webauthn.create" }
        };

        await Refused(() => SignIn(answer));
    }

    [Fact]
    public async Task AWrongOrigin_AlsoCannotAddADevice()
    {
        var userId = await Account();
        var options = await CreationOptions(userId);

        await Refused(
            () => Create(userId, options, _device.Create(options.OptionsJson, Honest with { Origin = "https://evil.example.test" })),
            PasskeyService.NotAdded);

        Assert.Equal(0, await PasskeyCount(userId));
    }

    [Fact]
    public async Task AChallenge_IsAnsweredOnce()
    {
        var userId = await Account();
        await Add(userId);
        var options = await SignInOptions();
        var credential = _device.SignIn(options.OptionsJson, Honest);
        await Answer(options.RequestId, credential);

        await Refused(() => Answer(options.RequestId, credential));
    }

    [Fact]
    public async Task AChallenge_Expires()
    {
        var userId = await Account();
        await Add(userId);
        var options = await SignInOptions();
        var credential = _device.SignIn(options.OptionsJson, Honest);

        _app.Clock.Now += PasskeyPolicy.ChallengeLifetime;

        await Refused(() => Answer(options.RequestId, credential));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{\"id\":\"x\",\"type\":\"public-key\",\"clientExtensionResults\":{},\"response\":{}}")]
    public async Task AnAnswerThatCannotBeRead_IsRefused_NotAnError(string credential)
    {
        var userId = await Account();
        await Add(userId);
        var options = await SignInOptions();

        await Refused(() => Answer(options.RequestId, credential));

        var creation = await CreationOptions(userId);
        await Refused(() => Create(userId, creation, credential), PasskeyService.NotAdded);
    }

    [Fact]
    public async Task AnUnknownDevice_IsRefused()
    {
        await Account();
        _device.UserHandle = null;
        var options = await SignInOptions();

        await Refused(() => Answer(options.RequestId, _device.SignIn(options.OptionsJson, Honest)));
    }

    [Fact]
    public async Task AddingADevice_AsksForThePassword_AndCountsWrongOnes()
    {
        var userId = await Account();
        for (var attempt = 0; attempt < PasswordGuessLimiter.MaxFailures; attempt++)
        {
            await Refused(() => CreationOptions(userId, "wrong-password"), PasskeyService.WrongPassword);
        }

        await Refused(() => CreationOptions(userId), PasskeyService.WrongPassword);
    }

    [Fact]
    public async Task ARequestMadeForOneAccount_CannotBeAnsweredByAnother()
    {
        var owner = await Account();
        var other = await Account(email: "other@example.test");
        var options = await CreationOptions(owner);
        var credential = _device.Create(options.OptionsJson, Honest);

        await Refused(() => Create(other, options, credential), PasskeyService.RequestExpired);

        Assert.Equal(0, await PasskeyCount(owner));
        Assert.Equal(0, await PasskeyCount(other));
    }

    [Fact]
    public async Task ANewPassword_VoidsADeviceRequestMadeBeforeIt()
    {
        var userId = await Account();
        var options = await CreationOptions(userId);
        var credential = _device.Create(options.OptionsJson, Honest);
        await ChangePassword(userId);

        await Refused(() => Create(userId, options, credential), PasskeyService.RequestExpired);
    }

    [Fact]
    public async Task ADevice_IsNotAddedTwice()
    {
        var userId = await Account();
        await Add(userId);

        await Refused(() => Add(userId), PasskeyService.NotAdded);

        Assert.Equal(1, await PasskeyCount(userId));
    }

    [Fact]
    public async Task AnAccount_HoldsAtMostTheLimit()
    {
        var userId = await Account();
        for (var number = 0; number < PasskeyPolicy.MaxPerAccount; number++)
        {
            using var device = new SoftAuthenticator();
            await Add(userId, device);
        }

        var refusal = await Assert.ThrowsAsync<AuthException>(() => CreationOptions(userId));

        Assert.Contains(PasskeyPolicy.MaxPerAccount.ToString(), refusal.Errors.Single());
        Assert.Equal(PasskeyPolicy.MaxPerAccount, await PasskeyCount(userId));
    }

    [Fact]
    public async Task APasswordReset_RemovesEveryDevice()
    {
        var userId = await Account();
        await Add(userId);
        using var second = new SoftAuthenticator();
        await Add(userId, second);

        await ResetPassword();

        Assert.Equal(0, await PasskeyCount(userId));
        await Refused(() => SignIn());
        var sent = await _app.Deliver();
        Assert.Contains("Prijave otiskom ili licem", sent.Single(mail => mail.Subject == "Lozinka je promenjena").Body);
    }

    [Fact]
    public async Task APasswordChangedWhileSignedIn_KeepsTheDevices()
    {
        var userId = await Account();
        await Add(userId);

        await ChangePassword(userId);

        Assert.Equal(userId, (await SignIn()).UserId);
    }

    /// <summary>
    /// The reset lands after the answer was checked and before it is stored. Without the lock and the second look,
    /// storing the counter would add the removed passkey back and sign in with it.
    /// </summary>
    [Fact]
    public async Task ASignInUnderWayDuringAReset_IsRefused_AndPutsNothingBack()
    {
        var userId = await Account();
        await Add(userId);
        var options = await SignInOptions();
        var credential = _device.SignIn(options.OptionsJson, Honest);
        _app.Interceptors.Add(new BeforeTransaction(ResetPassword));

        await Refused(() => Answer(options.RequestId, credential));

        Assert.Equal(0, await PasskeyCount(userId));
    }

    /// <summary>
    /// Removing a device changes no security stamp, so only the second look under the lock stops a sign-in that was
    /// under way (a lost phone being removed while someone holds it) from storing the device again.
    /// </summary>
    [Fact]
    public async Task ASignInUnderWayWhileTheDeviceIsRemoved_IsRefused_AndPutsNothingBack()
    {
        var userId = await Account();
        var added = await Add(userId);
        var options = await SignInOptions();
        var credential = _device.SignIn(options.OptionsJson, Honest);
        _app.Interceptors.Add(new BeforeTransaction(async () =>
        {
            Assert.True(await AsSignedIn(userId, passkeys => passkeys.DeleteAsync(userId, added.Id)));
            _app.SignedInAs = null;
        }));

        await Refused(() => Answer(options.RequestId, credential));

        Assert.Equal(0, await PasskeyCount(userId));
    }

    [Fact]
    public async Task AnUnconfirmedAddress_IsNotSignedInByAPasskeyEither()
    {
        var userId = await Account();
        await Add(userId);
        await using (var db = _app.Database.NewContext())
        {
            await db.Users.Where(user => user.Id == userId).ExecuteUpdateAsync(setters => setters
                .SetProperty(user => user.EmailConfirmed, false)
                .SetProperty(user => user.EmailConfirmationRequestedAtUtc, _app.Clock.Now.UtcDateTime));
        }

        await Refused(() => SignIn());

        _app.MailEnabled = false;
        Assert.Equal(userId, (await SignIn()).UserId);
    }

    [Fact]
    public async Task ADeletedDevice_DoesNotSignIn_AndAnotherAccountsCannotBeDeleted()
    {
        var owner = await Account();
        var other = await Account(email: "other@example.test");
        var added = await Add(owner);

        Assert.False(await AsSignedIn(other, passkeys => passkeys.DeleteAsync(other, added.Id)));
        Assert.False(await AsSignedIn(owner, passkeys => passkeys.DeleteAsync(owner, "not*base64")));
        Assert.Equal(1, await PasskeyCount(owner));

        Assert.True(await AsSignedIn(owner, passkeys => passkeys.DeleteAsync(owner, added.Id)));

        await Refused(() => SignIn());
    }

    [Fact]
    public async Task DeletingTheAccount_RemovesItsDevices()
    {
        var userId = await Account();
        await Add(userId);

        _app.SignedInAs = userId;
        await _app.InRequest(services => services.GetRequiredService<IAuthService>().DeleteAccountAsync(userId,
            new DeleteAccountDto { CurrentPassword = AccountHarness.Password, Confirmation = AccountDeletionPolicy.ConfirmationWord }));

        Assert.Equal(0, await PasskeyCount(userId));
    }

    /// <summary>The account deletion script and the cleanup of unconfirmed accounts rely on the database for this.</summary>
    [Fact]
    public void ThePasskeys_AreRemovedByTheDatabase_WithTheirAccount()
    {
        using var db = _app.Database.NewContext();
        var passkey = db.Model.FindEntityType(typeof(IdentityUserPasskey<Guid>))!;

        var owner = Assert.Single(passkey.GetForeignKeys(), key => key.PrincipalEntityType.ClrType == typeof(ApplicationUser));

        Assert.Equal(DeleteBehavior.Cascade, owner.DeleteBehavior);
        Assert.Equal("AspNetUserPasskeys", passkey.GetTableName());
    }

    [Fact]
    public async Task TheDataExport_NamesTheDevices_WithoutTheirKeys()
    {
        var userId = await Account();
        await Add(userId, name: "Telefon u torbi");

        await using var db = _app.Database.NewContextFor(userId);
        var export = await new Infrastructure.Privacy.DataExportService(db, _app.Clock).ExportAsync(userId);
        var json = System.Text.Json.JsonSerializer.Serialize(export["passkeys"]);

        Assert.Contains("Telefon u torbi", json);
        Assert.DoesNotContain("PublicKey", json);
        Assert.DoesNotContain("Attestation", json);
    }

    [Fact]
    public async Task AServerWithoutItsAddress_NeitherAddsNorAcceptsDevices()
    {
        using var app = new AccountHarness(configure: services =>
            services.Configure<PasskeySettings>(settings => settings.ServerDomain = string.Empty));

        await Assert.ThrowsAsync<PasskeysNotConfiguredException>(() =>
            app.InRequest(services => services.GetRequiredService<IPasskeyService>().SignInOptionsAsync()));
        await Assert.ThrowsAsync<PasskeysNotConfiguredException>(() =>
            app.InRequest(services => services.GetRequiredService<IPasskeyService>()
                .SignInAsync(new PasskeyAnswerDto { RequestId = "x", CredentialJson = "{}" })));
    }

    [Fact]
    public void TheChallengesForSigningIn_AreBounded_AndCannotPushOutThoseForAdding()
    {
        var store = new PasskeyChallengeStore(_app.Clock);
        var registration = store.AddRegistration("r", Guid.NewGuid(), "stamp");
        var first = store.AddSignIn("0", "198.51.100.0");
        _app.Clock.Now += TimeSpan.FromSeconds(1);

        var last = first;
        for (var number = 1; number <= PasskeyPolicy.MaxPendingSignIns; number++)
        {
            last = store.AddSignIn(number.ToString(), "client-" + number);
        }

        Assert.Null(store.TakeSignIn(first));
        Assert.NotNull(store.TakeSignIn(last));
        Assert.NotNull(store.TakeRegistration(registration));
    }

    [Fact]
    public void OneAddress_PushesOutOnlyItsOwnChallenges()
    {
        var store = new PasskeyChallengeStore(_app.Clock);
        var owners = store.AddSignIn("owner", "198.51.100.1");
        _app.Clock.Now += TimeSpan.FromSeconds(1);

        var flood = new List<string>();
        for (var number = 0; number <= PasskeyPolicy.MaxPendingSignInsPerAddress; number++)
        {
            _app.Clock.Now += TimeSpan.FromMilliseconds(1);
            flood.Add(store.AddSignIn("flood", "203.0.113.66"));
        }

        Assert.NotNull(store.TakeSignIn(owners));
        Assert.Null(store.TakeSignIn(flood[0]));
        Assert.All(flood.Skip(1), requestId => Assert.NotNull(store.TakeSignIn(requestId)));
    }

    [Fact]
    public void ANewRequestForADevice_ReplacesTheAccountsPreviousOne_Only()
    {
        var store = new PasskeyChallengeStore(_app.Clock);
        var account = Guid.NewGuid();
        var others = store.AddRegistration("o", Guid.NewGuid(), "stamp");
        var first = store.AddRegistration("1", account, "stamp");
        var second = store.AddRegistration("2", account, "stamp");

        Assert.Null(store.TakeRegistration(first));
        Assert.NotNull(store.TakeRegistration(second));
        Assert.NotNull(store.TakeRegistration(others));
    }

    [Fact]
    public void ASignInChallenge_CannotAnswerForAdding_NorTheOtherWayRound()
    {
        var store = new PasskeyChallengeStore(_app.Clock);

        Assert.Null(store.TakeRegistration(store.AddSignIn("s", "198.51.100.1")));
        Assert.Null(store.TakeSignIn(store.AddRegistration("r", Guid.NewGuid(), "stamp")));
    }

    /// <summary>
    /// The check of the access token reads the account into the request's context before the service takes the
    /// lock. A sign-in in between changes the row; saving the copy read before would fail.
    /// </summary>
    [Fact]
    public async Task RemovingADevice_Works_AfterAnotherRequestChangedTheAccountSinceItWasRead()
    {
        var userId = await Account();
        var added = await Add(userId);
        using var second = new SoftAuthenticator();
        await Add(userId, second);
        var options = await SignInOptions();
        var answer = second.SignIn(options.OptionsJson, Honest);

        _app.SignedInAs = userId;
        await using var scope = _app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.NotNull(await users.FindByIdAsync(userId.ToString()));
        await Answer(options.RequestId, answer);
        _app.SignedInAs = userId;

        Assert.True(await scope.ServiceProvider.GetRequiredService<IPasskeyService>().DeleteAsync(userId, added.Id));
        Assert.Equal(1, await PasskeyCount(userId));
    }

    /// <summary>A sign-in lands after the reset read the account from its link and before it holds the lock.</summary>
    [Fact]
    public async Task APasswordReset_Succeeds_WhenASignInLandsJustBeforeIt()
    {
        var userId = await Account();
        await Add(userId);
        var options = await SignInOptions();
        var answer = _device.SignIn(options.OptionsJson, Honest);
        _app.SignedInAs = null;
        _app.Ask(StrengthPlanner.Application.Interfaces.AccountMailKind.PasswordReset);
        var (user, token) = AccountHarness.LinkIn((await _app.Deliver()).Last(), "reset-password");
        AuthResponseDto? signedIn = null;
        _app.Interceptors.Add(new BeforeTransaction(async () => signedIn = await Answer(options.RequestId, answer)));

        await _app.InRequest(services => services.GetRequiredService<IAccountRecoveryService>()
            .ResetPasswordAsync(new ResetPasswordDto { UserId = user, Token = token, NewPassword = AccountHarness.NewPassword }));

        Assert.NotNull(signedIn);
        Assert.Equal(0, await PasskeyCount(userId));
        Assert.False(await _app.IsAccepted(signedIn!.Token));
    }

    [Theory]
    [InlineData(nameof(PasskeysController.SignInOptions), true, "auth")]
    [InlineData(nameof(PasskeysController.SignInWithPasskey), true, "auth")]
    [InlineData(nameof(PasskeysController.CreationOptions), false, "auth")]
    [InlineData(nameof(PasskeysController.Create), false, "auth")]
    [InlineData(nameof(PasskeysController.List), false, null)]
    [InlineData(nameof(PasskeysController.Delete), false, null)]
    public void OnlySigningIn_IsAnonymous_AndWhatCanBeGuessedIsLimited(string action, bool anonymous, string? policy)
    {
        var method = typeof(PasskeysController).GetMethod(action)!;

        Assert.Equal(anonymous, method.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute), true).Length > 0);
        Assert.Equal(policy, method.GetCustomAttributes(typeof(Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute), true)
            .Cast<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>().SingleOrDefault()?.PolicyName);
        Assert.Empty(typeof(PasskeysController).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute), true));
    }

    private Task ChangePassword(Guid userId)
    {
        _app.SignedInAs = userId;
        return _app.InRequest(services => services.GetRequiredService<IAuthService>().ChangePasswordAsync(userId,
            new ChangePasswordDto { CurrentPassword = AccountHarness.Password, NewPassword = AccountHarness.NewPassword }));
    }

    private async Task ResetPassword()
    {
        _app.SignedInAs = null;
        _app.Ask(StrengthPlanner.Application.Interfaces.AccountMailKind.PasswordReset);
        var (userId, token) = AccountHarness.LinkIn((await _app.Deliver()).Last(), "reset-password");
        await _app.InRequest(services => services.GetRequiredService<IAccountRecoveryService>()
            .ResetPasswordAsync(new ResetPasswordDto { UserId = userId, Token = token, NewPassword = AccountHarness.NewPassword }));
    }

    private sealed class BeforeTransaction(Func<Task> otherRequest) : DbTransactionInterceptor
    {
        private bool _done;

        public override async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection,
            TransactionStartingEventData eventData,
            InterceptionResult<DbTransaction> result,
            CancellationToken cancellationToken = default)
        {
            if (!_done)
            {
                _done = true;
                await otherRequest();
            }

            return result;
        }
    }
}
