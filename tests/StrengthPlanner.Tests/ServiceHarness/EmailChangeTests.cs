using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StrengthPlanner.API.Controllers;
using StrengthPlanner.Application.DTOs.Auth;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Application.Security;
using StrengthPlanner.Infrastructure.Authentication;
using StrengthPlanner.Infrastructure.Identity;
using StrengthPlanner.Infrastructure.Mail;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// Changing the address of an account: the request with the password, the link that goes to the new address, the
/// warning that goes to the old one, and the confirmation with the password again that moves the address and the
/// user name together, signs every device out and tells the old address.
/// </summary>
public class EmailChangeTests : IDisposable
{
    private const string NewAddress = "nova.adresa@example.test";
    private const string Guesser = "198.51.100.7";
    private const string Owner = "203.0.113.10";

    private readonly AccountHarness _app = new();
    private Guid _userId;

    public void Dispose() => _app.Dispose();

    /// <summary>An account that confirmed its address and is signed in.</summary>
    private async Task<AuthResponseDto> ConfirmedAccount(AccountHarness? app = null)
    {
        app ??= _app;
        await app.Register();
        var (userId, token) = AccountHarness.LinkIn((await app.Deliver())[0], "confirm-email");
        await app.InRequest(services => services.GetRequiredService<IAccountRecoveryService>()
            .ConfirmEmailAsync(new ConfirmEmailDto { UserId = userId, Token = token, Password = AccountHarness.Password }));
        var signedIn = await app.Login();
        _userId = signedIn.UserId;
        return signedIn;
    }

    private Task Request(Guid userId, string newEmail = NewAddress, string password = AccountHarness.Password,
        AccountHarness? app = null) => (app ?? _app).InRequest(services => services.GetRequiredService<IAuthService>()
        .RequestEmailChangeAsync(userId, new ChangeEmailDto { NewEmail = newEmail, CurrentPassword = password }));

    private Task<string> Confirm(string userId, string token, string password = AccountHarness.Password,
        AccountHarness? app = null) => (app ?? _app).InRequest(services => services
        .GetRequiredService<IAccountRecoveryService>()
        .ConfirmEmailChangeAsync(new ConfirmEmailDto { UserId = userId, Token = token, Password = password }));

    /// <summary>Asks for the change and returns what the new address was sent.</summary>
    private async Task<(string UserId, string Token)> RequestAndTakeTheLink(
        Guid userId, string newEmail = NewAddress, AccountHarness? app = null)
    {
        await Request(userId, newEmail, app: app);
        var sent = await (app ?? _app).Deliver();
        return AccountHarness.LinkIn(sent.Single(mail => mail.To == newEmail), "confirm-email-change");
    }

    private ApplicationUser Account(AccountHarness? app = null)
    {
        using var db = (app ?? _app).Database.NewContext();
        return db.Users.AsNoTracking().Single(user => user.Id == _userId);
    }

    // ---------------------------------------------------------------- the request

    [Fact]
    public async Task TheRequest_StoresTheNewAddressAsWaiting_AndLeavesTheAccountAsItWas()
    {
        var account = await ConfirmedAccount();

        await Request(account.UserId);

        var user = Account();
        Assert.Equal(NewAddress, user.PendingEmail);
        Assert.Equal(_app.Clock.Now.UtcDateTime, user.PendingEmailRequestedAtUtc);
        Assert.Equal(AccountHarness.Email, user.Email);
        Assert.Equal(AccountHarness.Email, user.UserName);
        // The cleanup of unconfirmed accounts deletes by this flag, so a waiting change must not touch it.
        Assert.True(user.EmailConfirmed);
    }

    [Fact]
    public async Task TheLink_GoesToTheNewAddress_AndTheWarningToTheOldOne_AndNeitherNamesTheOther()
    {
        var account = await ConfirmedAccount();

        await Request(account.UserId);
        var sent = await _app.Deliver();

        Assert.Equal(2, sent.Count);
        var link = Assert.Single(sent, mail => mail.To == NewAddress);
        var warning = Assert.Single(sent, mail => mail.To == AccountHarness.Email);
        Assert.Equal("Potvrdi novu email adresu", link.Subject);
        Assert.Equal("Zatražena je promena email adrese", warning.Subject);
        Assert.StartsWith(
            $"{AccountHarness.BaseUrl}/confirm-email-change#uid=",
            link.Body.Split('\n').Single(line => line.StartsWith(AccountHarness.BaseUrl) && line.Contains("token=")));

        // The warning carries no link that could be followed by whoever reads it, and neither names an address.
        Assert.DoesNotContain("token=", warning.Body);
        foreach (var mail in sent)
        {
            Assert.DoesNotContain(NewAddress, mail.Body + mail.HtmlBody);
            Assert.DoesNotContain(AccountHarness.Email, mail.Body + mail.HtmlBody);
            Assert.NotNull(mail.HtmlBody);
        }
    }

    [Fact]
    public async Task TheMessagesOfAChange_AreTheSameInBothVersions()
    {
        var account = await ConfirmedAccount();
        var (userId, token) = await RequestAndTakeTheLink(account.UserId);
        await Confirm(userId, token);
        var notice = Assert.Single(await _app.Deliver());

        Assert.Equal("Email adresa naloga je promenjena", notice.Subject);
        Assert.Equal(AccountHarness.Email, notice.To);
        Assert.NotNull(notice.HtmlBody);
        Assert.Equal(
            notice.Body.Split('\n').Where(line => line.StartsWith(AccountHarness.BaseUrl)).ToList(),
            MailLayoutTests.HrefsOf(notice.HtmlBody!).ToList());
    }

    [Fact]
    public async Task AWrongPassword_IsRefused_AndCountedPerAddress_NotPerAccount()
    {
        var account = await ConfirmedAccount();

        _app.ClientAddress.Value = Guesser;
        for (var guess = 0; guess < PasswordGuessLimiter.MaxFailures; guess++)
        {
            await Assert.ThrowsAsync<AuthException>(() => Request(account.UserId, password: "wrong-" + guess));
        }

        // The right password from the guessing address is refused too, and nothing was stored or sent.
        await Assert.ThrowsAsync<AuthException>(() => Request(account.UserId));
        Assert.Null(Account().PendingEmail);
        Assert.Empty(await _app.Deliver());

        _app.ClientAddress.Value = Owner;
        await Request(account.UserId);
        Assert.Equal(NewAddress, Account().PendingEmail);
    }

    [Fact]
    public async Task AnAddressOfAnotherAccount_IsAnsweredLikeAFreeOne_AndStoresAndSendsNothing()
    {
        var account = await ConfirmedAccount();
        var other = _app.Database.AddUser();
        string takenAddress;
        await using (var db = _app.Database.NewContext())
        {
            takenAddress = (await db.Users.AsNoTracking().SingleAsync(user => user.Id == other)).Email!;
        }

        await Request(account.UserId, takenAddress);

        Assert.Null(Account().PendingEmail);
        Assert.Empty(await _app.Deliver());
    }

    [Fact]
    public async Task TheAddressTheAccountHasAlready_IsRefused_InAnyCase()
    {
        var account = await ConfirmedAccount();

        var refusal = await Assert.ThrowsAsync<AuthException>(
            () => Request(account.UserId, AccountHarness.Email.ToUpperInvariant()));

        Assert.Contains("ista kao trenutna", refusal.Errors.Single());
        Assert.Null(Account().PendingEmail);
    }

    [Fact]
    public async Task WithoutMail_TheRequestIsRefusedAsAStateOfTheServer()
    {
        using var noMail = new AccountHarness(mailEnabled: false);
        var registered = (await noMail.Register())!;

        await Assert.ThrowsAsync<MailNotConfiguredException>(() => Request(registered.UserId, app: noMail));
    }

    [Fact]
    public async Task ANewRequest_ReplacesTheOldOne_AndTheOldLinkStopsWorking()
    {
        var account = await ConfirmedAccount();
        var first = await RequestAndTakeTheLink(account.UserId, "prva@example.test");
        _app.Clock.Now += AccountMailPolicy.CooldownPerAccount + TimeSpan.FromSeconds(1);
        var second = await RequestAndTakeTheLink(account.UserId, "druga@example.test");

        await Assert.ThrowsAsync<AuthException>(() => Confirm(first.UserId, first.Token));
        Assert.Equal("druga@example.test", await Confirm(second.UserId, second.Token));
    }

    [Fact]
    public async Task AFastSecondRequest_IsNotSentAnotherMessage_BecauseOfTheSpacing()
    {
        var account = await ConfirmedAccount();
        await Request(account.UserId, "prva@example.test");
        await _app.Deliver();

        await Request(account.UserId, "druga@example.test");

        Assert.Empty(await _app.Deliver());
    }

    // ---------------------------------------------------------------- the confirmation

    [Fact]
    public async Task TheLinkWithThePassword_MovesTheAddressAndTheUserNameTogether_AndSignsEveryDeviceOut()
    {
        var account = await ConfirmedAccount();
        var (userId, token) = await RequestAndTakeTheLink(account.UserId);

        var returned = await Confirm(userId, token);

        Assert.Equal(NewAddress, returned);
        var user = Account();
        Assert.Equal(NewAddress, user.Email);
        Assert.Equal(NewAddress, user.UserName);
        Assert.Equal(NewAddress.ToUpperInvariant(), user.NormalizedEmail);
        Assert.Equal(NewAddress.ToUpperInvariant(), user.NormalizedUserName);
        Assert.True(user.EmailConfirmed);
        Assert.Null(user.PendingEmail);
        Assert.Null(user.PendingEmailRequestedAtUtc);

        // The stamp moved: the old access token and the old session are gone at once.
        Assert.False(await _app.IsAccepted(account.Token));
        Assert.Null(await _app.Refresh(account.RefreshToken));
        await using (var db = _app.Database.NewContext())
        {
            Assert.Empty(db.LoginSessions);
        }

        // The old address no longer signs in, the new one does, with the same password.
        await Assert.ThrowsAsync<AuthException>(() => _app.Login(email: AccountHarness.Email));
        Assert.NotEmpty((await _app.Login(email: NewAddress)).Token);
    }

    [Fact]
    public async Task TheOldAddress_IsToldAfterTheChange_WithoutAnyLinkToUndoIt()
    {
        var account = await ConfirmedAccount();
        var (userId, token) = await RequestAndTakeTheLink(account.UserId);

        await Confirm(userId, token);

        var notice = Assert.Single(await _app.Deliver());
        Assert.Equal(AccountHarness.Email, notice.To);
        Assert.DoesNotContain("token=", notice.Body);
        Assert.DoesNotContain(NewAddress, notice.Body + notice.HtmlBody);
    }

    [Fact]
    public async Task ALink_WorksOnce()
    {
        var account = await ConfirmedAccount();
        var (userId, token) = await RequestAndTakeTheLink(account.UserId);
        await Confirm(userId, token);

        await Assert.ThrowsAsync<AuthException>(() => Confirm(userId, token));
    }

    [Fact]
    public async Task TheLinkAlone_DoesNotChangeTheAddress_WithoutThePasswordOfTheAccount()
    {
        var account = await ConfirmedAccount();
        var (userId, token) = await RequestAndTakeTheLink(account.UserId);

        await Assert.ThrowsAsync<AuthException>(() => Confirm(userId, token, "not-the-password-at-all"));

        Assert.Equal(AccountHarness.Email, Account().Email);
        Assert.Equal(NewAddress, Account().PendingEmail);
    }

    [Fact]
    public async Task GuessingThePasswordOnThePage_StopsTheGuessingAddress_NotTheOwner()
    {
        var account = await ConfirmedAccount();
        var (userId, token) = await RequestAndTakeTheLink(account.UserId);

        _app.ClientAddress.Value = Guesser;
        for (var guess = 0; guess < PasswordGuessLimiter.MaxFailures; guess++)
        {
            await Assert.ThrowsAsync<AuthException>(() => Confirm(userId, token, "wrong-" + guess));
        }

        await Assert.ThrowsAsync<AuthException>(() => Confirm(userId, token));

        _app.ClientAddress.Value = Owner;
        Assert.Equal(NewAddress, await Confirm(userId, token));
    }

    [Fact]
    public async Task AnExpiredLink_IsRefused()
    {
        using var short_ = new AccountHarness(configure: services =>
            services.Configure<EmailChangeTokenOptions>(options => options.TokenLifespan = TimeSpan.FromMinutes(-1)));
        var account = await ConfirmedAccount(short_);
        var (userId, token) = await RequestAndTakeTheLink(account.UserId, app: short_);

        await Assert.ThrowsAsync<AuthException>(() => Confirm(userId, token, app: short_));
    }

    [Fact]
    public async Task ACancelledChange_HasNothingToConfirm_AndCancellingNothingIsNotAnError()
    {
        var account = await ConfirmedAccount();
        var (userId, token) = await RequestAndTakeTheLink(account.UserId);

        await _app.InRequest(services => services.GetRequiredService<IAuthService>().CancelEmailChangeAsync(account.UserId));
        await _app.InRequest(services => services.GetRequiredService<IAuthService>().CancelEmailChangeAsync(account.UserId));

        Assert.Null(Account().PendingEmail);
        await Assert.ThrowsAsync<AuthException>(() => Confirm(userId, token));
        Assert.Equal(AccountHarness.Email, Account().Email);
    }

    [Fact]
    public async Task ANewPassword_EndsTheLinkOfAChangeThatWaits()
    {
        var account = await ConfirmedAccount();
        var (userId, token) = await RequestAndTakeTheLink(account.UserId);

        await _app.InRequest(services => services.GetRequiredService<IAuthService>().ChangePasswordAsync(
            account.UserId,
            new ChangePasswordDto { CurrentPassword = AccountHarness.Password, NewPassword = AccountHarness.NewPassword }));

        await Assert.ThrowsAsync<AuthException>(() => Confirm(userId, token, AccountHarness.NewPassword));
    }

    /// <summary>A link made for another purpose cannot move the address, and this link cannot do anything else.</summary>
    [Fact]
    public async Task TheLinksOfOtherPurposes_AreNotInterchangeable_WithTheLinkOfAChange()
    {
        await _app.Register();
        var confirmation = AccountHarness.LinkIn((await _app.Deliver())[0], "confirm-email");
        await _app.InRequest(services => services.GetRequiredService<IAccountRecoveryService>().ConfirmEmailAsync(
            new ConfirmEmailDto { UserId = confirmation.UserId, Token = confirmation.Token, Password = AccountHarness.Password }));
        var account = await _app.Login();
        _userId = account.UserId;
        _app.Ask(AccountMailKind.PasswordReset);
        var reset = AccountHarness.LinkIn(Assert.Single(await _app.Deliver()), "reset-password");
        _app.Clock.Now += AccountMailPolicy.CooldownPerAccount + TimeSpan.FromSeconds(1);
        var change = await RequestAndTakeTheLink(account.UserId);

        // The links of a confirmation and of a new password do not change the address...
        await Assert.ThrowsAsync<AuthException>(() => Confirm(confirmation.UserId, confirmation.Token));
        await Assert.ThrowsAsync<AuthException>(() => Confirm(reset.UserId, reset.Token));
        // ...and the link of a change sets no password and confirms nothing else.
        await Assert.ThrowsAsync<AuthException>(() => _app.InRequest(services => services
            .GetRequiredService<IAccountRecoveryService>().ResetPasswordAsync(new ResetPasswordDto
            {
                UserId = change.UserId, Token = change.Token, NewPassword = "a-password-that-is-long-enough"
            })));
        Assert.Equal(AccountHarness.Email, Account().Email);
    }

    [Fact]
    public async Task AnAddressTakenInTheMeantime_IsRefused_AndTheAccountStaysAsItWas()
    {
        var account = await ConfirmedAccount();
        var (userId, token) = await RequestAndTakeTheLink(account.UserId);
        await using (var db = _app.Database.NewContext())
        {
            db.Users.Add(new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = NewAddress,
                NormalizedUserName = NewAddress.ToUpperInvariant(),
                Email = NewAddress,
                NormalizedEmail = NewAddress.ToUpperInvariant()
            });
            await db.SaveChangesAsync();
        }

        var refusal = await Assert.ThrowsAsync<AuthException>(() => Confirm(userId, token));

        Assert.Contains("nije slobodna", refusal.Errors.Single());
        Assert.Equal(AccountHarness.Email, Account().Email);
        Assert.NotEmpty((await _app.Login()).Token);
    }

    // ---------------------------------------------------------------- what the screen reads

    [Fact]
    public async Task TheCurrentUser_ShowsAWaitingChangeHalfHidden_UntilItExpires()
    {
        var account = await ConfirmedAccount();
        await Request(account.UserId);

        var shown = await _app.InRequest(services => services.GetRequiredService<IAuthService>().GetCurrentUserAsync(account.UserId));
        Assert.Equal("n***@example.test", shown!.PendingEmailMasked);

        _app.Clock.Now += AccountMailPolicy.EmailChangeLifetime + TimeSpan.FromMinutes(1);
        var later = await _app.InRequest(services => services.GetRequiredService<IAuthService>().GetCurrentUserAsync(account.UserId));
        Assert.Null(later!.PendingEmailMasked);
    }

    [Theory]
    [InlineData("nova@primer.com", "n***@primer.com")]
    [InlineData("a@b.c", "a***@b.c")]
    [InlineData("bez-znaka", "***")]
    [InlineData("@samo.domen", "***")]
    public void Masking_ShowsTheFirstLetterAndTheDomain(string address, string expected)
    {
        Assert.Equal(expected, EmailMasking.Mask(address));
    }

    // ---------------------------------------------------------------- limits, wiring, data

    [Fact]
    public void TheNoticeOfAChange_IsNeverHeldBack_AsTheNoticeOfAPasswordIs()
    {
        var throttle = _app.Services.GetRequiredService<AccountMailThrottle>();
        var user = Guid.NewGuid();

        for (var count = 0; count < 5; count++)
        {
            Assert.Equal(MailPermit.Granted, throttle.TryAcquire(user, AccountMailKind.EmailChanged, out _));
        }
    }

    [Fact]
    public void TheLinkOfAChange_IsHeldToTheSpacingOfEveryOtherLink()
    {
        var throttle = _app.Services.GetRequiredService<AccountMailThrottle>();
        var user = Guid.NewGuid();

        Assert.Equal(MailPermit.Granted, throttle.TryAcquire(user, AccountMailKind.EmailChangeConfirmation, out _));
        Assert.Equal(MailPermit.AccountLimit, throttle.TryAcquire(user, AccountMailKind.EmailChangeConfirmation, out _));
    }

    [Fact]
    public void TheLifetimeOfTheLink_IsWhatTheMessageAndTheScreenSay()
    {
        Assert.Equal(TimeSpan.FromHours(24), AccountMailPolicy.EmailChangeLifetime);
        Assert.Equal(
            AccountMailPolicy.EmailChangeLifetime,
            _app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<EmailChangeTokenOptions>>().Value.TokenLifespan);
    }

    [Fact]
    public void ThePendingAddress_FitsTheLimitOfAnAddress()
    {
        using var database = new SqliteDatabase();
        using var context = database.NewContext();

        var property = context.Model.FindEntityType(typeof(ApplicationUser))!.FindProperty(nameof(ApplicationUser.PendingEmail))!;

        Assert.Equal(EmailPolicy.MaximumLength, property.GetMaxLength());
    }

    [Theory]
    [InlineData(nameof(AuthController.ChangeEmail), "recovery", false)]
    [InlineData(nameof(AuthController.CancelEmailChange), "auth", false)]
    public void TheSignedInRoutes_NeedASignInAndHaveALimit(string action, string policy, bool anonymous)
    {
        var method = typeof(AuthController).GetMethod(action)!;

        Assert.Equal(anonymous, method.GetCustomAttribute<AllowAnonymousAttribute>() is not null);
        Assert.Equal(policy, method.GetCustomAttribute<EnableRateLimitingAttribute>()?.PolicyName);
    }

    [Fact]
    public void TheConfirmation_IsAnonymousAndLimited_LikeTheOtherLinksFromAMessage()
    {
        var method = typeof(AccountRecoveryController).GetMethod(nameof(AccountRecoveryController.ConfirmEmailChange))!;

        Assert.NotNull(typeof(AccountRecoveryController).GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Equal("auth", method.GetCustomAttribute<EnableRateLimitingAttribute>()?.PolicyName);
    }

    [Fact]
    public void EveryKindOfMessage_IsKnownHere_SoANewOneCannotBeAddedWithoutATestOfItsText()
    {
        // The composer answers nothing for a kind it has no text for. Adding a kind means adding it to the list in
        // MailLayoutTests and to the tests of this class, and this count is what makes that visible.
        Assert.Equal(7, Enum.GetValues<AccountMailKind>().Length);
    }
}
