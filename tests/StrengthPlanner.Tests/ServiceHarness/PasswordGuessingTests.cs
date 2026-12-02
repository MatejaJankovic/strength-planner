using System.Net;
using Microsoft.Extensions.DependencyInjection;
using StrengthPlanner.API.Security;
using StrengthPlanner.Application.DTOs.Auth;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Application.Security;
using StrengthPlanner.Infrastructure.Mail;
using StrengthPlanner.Infrastructure.Authentication;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// Five wrong passwords stop the address they came from, for the account they were tried on. The account itself is
/// not locked: with Identity's own lockout, anyone who knew an address could keep its owner out by guessing, and
/// these tests would have failed for that behaviour at the second one.
/// </summary>
public class PasswordGuessingTests : IDisposable
{
    private const string Guesser = "198.51.100.7";
    private const string Owner = "203.0.113.10";

    private readonly AccountHarness _app = new(mailEnabled: false);

    public void Dispose() => _app.Dispose();

    private async Task GuessWrongTimes(int times)
    {
        _app.ClientAddress.Value = Guesser;
        for (var guess = 0; guess < times; guess++)
        {
            await Assert.ThrowsAsync<AuthException>(() => _app.Login("wrong-password-" + guess));
        }
    }

    [Fact]
    public async Task FiveWrongPasswords_RefuseTheRightOneFromThatAddress()
    {
        await _app.Register();

        await GuessWrongTimes(PasswordGuessLimiter.MaxFailures);

        // The sixth is the right password and is refused with the same message as a wrong one.
        var refused = await Assert.ThrowsAsync<AuthException>(() => _app.Login());
        Assert.Contains("email ili lozinka", string.Join(" ", refused.Errors).ToLowerInvariant(),
            StringComparison.Ordinal);
    }

    /// <summary>The point of the change: the owner is not locked out by someone else's guesses.</summary>
    [Fact]
    public async Task TheOwner_StillSignsInFromTheirOwnAddress_WhileTheGuesserIsRefused()
    {
        await _app.Register();
        await GuessWrongTimes(PasswordGuessLimiter.MaxFailures * 3);

        _app.ClientAddress.Value = Owner;
        var signedIn = await _app.Login();

        Assert.NotNull(signedIn.Token);
    }

    [Fact]
    public async Task TheRefusal_EndsAfterFiveMinutes()
    {
        await _app.Register();
        await GuessWrongTimes(PasswordGuessLimiter.MaxFailures);

        _app.Clock.Now += PasswordGuessLimiter.BlockedFor - TimeSpan.FromSeconds(1);
        await Assert.ThrowsAsync<AuthException>(() => _app.Login());

        _app.Clock.Now += TimeSpan.FromSeconds(2);
        Assert.NotNull((await _app.Login()).Token);
    }

    [Fact]
    public async Task ARightPassword_ClearsWhatWasCounted()
    {
        await _app.Register();
        await GuessWrongTimes(PasswordGuessLimiter.MaxFailures - 1);
        await _app.Login();

        // Four more would be refused at the fifth if the earlier four were still counted.
        await GuessWrongTimes(PasswordGuessLimiter.MaxFailures - 1);
        Assert.NotNull((await _app.Login()).Token);
    }

    [Fact]
    public async Task ChangingThePassword_IsGuardedTheSame_AndNotByTheAccount()
    {
        var registered = await _app.Register();
        var userId = registered!.UserId;

        _app.ClientAddress.Value = Guesser;
        for (var guess = 0; guess < PasswordGuessLimiter.MaxFailures; guess++)
        {
            await Assert.ThrowsAsync<AuthException>(() => ChangePassword(userId, "wrong-" + guess));
        }

        // Right current password, still refused from this address.
        await Assert.ThrowsAsync<AuthException>(() => ChangePassword(userId, AccountHarness.Password));

        _app.ClientAddress.Value = Owner;
        Assert.NotNull((await ChangePassword(userId, AccountHarness.Password)).Token);
    }

    [Fact]
    public async Task DeletingTheAccount_IsGuardedTheSame_AndNotByTheAccount()
    {
        var registered = await _app.Register();
        var userId = registered!.UserId;

        _app.ClientAddress.Value = Guesser;
        for (var guess = 0; guess < PasswordGuessLimiter.MaxFailures; guess++)
        {
            await Assert.ThrowsAsync<AuthException>(() => DeleteAccount(userId, "wrong-" + guess));
        }

        await Assert.ThrowsAsync<AuthException>(() => DeleteAccount(userId, AccountHarness.Password));
        await using (var db = _app.Database.NewContext())
        {
            Assert.Equal(1, db.Users.Count(user => user.Email == AccountHarness.Email));
        }

        _app.ClientAddress.Value = Owner;
        await DeleteAccount(userId, AccountHarness.Password);
        await using var after = _app.Database.NewContext();
        Assert.Equal(0, after.Users.Count(user => user.Email == AccountHarness.Email));
    }

    private Task DeleteAccount(Guid userId, string currentPassword) => _app.InRequest(services =>
        services.GetRequiredService<IAuthService>().DeleteAccountAsync(userId, new DeleteAccountDto
        {
            CurrentPassword = currentPassword,
            Confirmation = AccountDeletionPolicy.ConfirmationWord
        }));

    private Task<AuthResponseDto> ChangePassword(Guid userId, string currentPassword) => _app.InRequest(services =>
        services.GetRequiredService<IAuthService>().ChangePasswordAsync(userId, new ChangePasswordDto
        {
            CurrentPassword = currentPassword,
            NewPassword = AccountHarness.NewPassword
        }));
}

public class PasswordGuessLimiterTests
{
    private readonly SettableClock _clock = new();
    private readonly PasswordGuessLimiter _limiter;
    private readonly Guid _account = Guid.NewGuid();

    public PasswordGuessLimiterTests()
    {
        _limiter = new PasswordGuessLimiter(_clock);
    }

    private void Fail(Guid account, string? address, int times)
    {
        for (var failure = 0; failure < times; failure++)
        {
            _limiter.RecordFailure(account, address);
        }
    }

    [Fact]
    public void TheFifthFailure_BlocksThatPairOnly()
    {
        Fail(_account, "a", PasswordGuessLimiter.MaxFailures - 1);
        Assert.False(_limiter.IsBlocked(_account, "a"));

        Fail(_account, "a", 1);

        Assert.True(_limiter.IsBlocked(_account, "a"));
        Assert.False(_limiter.IsBlocked(_account, "b"));
        Assert.False(_limiter.IsBlocked(Guid.NewGuid(), "a"));
    }

    [Fact]
    public void ABlockedPair_IsNotExtendedByLaterFailures()
    {
        Fail(_account, "a", PasswordGuessLimiter.MaxFailures);
        _clock.Now += TimeSpan.FromMinutes(4);
        Fail(_account, "a", 10);

        _clock.Now += TimeSpan.FromMinutes(1) + TimeSpan.FromSeconds(1);

        Assert.False(_limiter.IsBlocked(_account, "a"));
    }

    [Fact]
    public void AfterTheBlock_CountingStartsOver()
    {
        Fail(_account, "a", PasswordGuessLimiter.MaxFailures);
        _clock.Now += PasswordGuessLimiter.BlockedFor + TimeSpan.FromSeconds(1);

        Fail(_account, "a", PasswordGuessLimiter.MaxFailures - 1);

        Assert.False(_limiter.IsBlocked(_account, "a"));
    }

    [Fact]
    public void ClearAccount_ForgetsEveryAddressOfThatAccountOnly()
    {
        var other = Guid.NewGuid();
        Fail(_account, "a", PasswordGuessLimiter.MaxFailures);
        Fail(_account, "b", PasswordGuessLimiter.MaxFailures);
        Fail(other, "a", PasswordGuessLimiter.MaxFailures);

        _limiter.ClearAccount(_account);

        Assert.False(_limiter.IsBlocked(_account, "a"));
        Assert.False(_limiter.IsBlocked(_account, "b"));
        Assert.True(_limiter.IsBlocked(other, "a"));
    }

    [Fact]
    public void AnUnknownAddress_IsOneAddress_NotNoAddress()
    {
        Fail(_account, null, PasswordGuessLimiter.MaxFailures);

        Assert.True(_limiter.IsBlocked(_account, null));
        Assert.True(_limiter.IsBlocked(_account, " "));
        Assert.False(_limiter.IsBlocked(_account, "a"));
    }

    [Fact]
    public void OldPairs_AreRemoved_WhenTheNextFailureComesAfterTheWindow()
    {
        Fail(Guid.NewGuid(), "a", PasswordGuessLimiter.MaxFailures);
        _limiter.RecordFailure(Guid.NewGuid(), "b");
        _limiter.RecordFailure(Guid.NewGuid(), "c");
        Assert.Equal(3, _limiter.Count);

        _clock.Now += PasswordGuessLimiter.CountWindow + TimeSpan.FromMinutes(2);
        _limiter.RecordFailure(Guid.NewGuid(), "d");

        Assert.Equal(1, _limiter.Count);
    }

    /// <summary>A flood of failures must not scan the whole table every time.</summary>
    [Fact]
    public void ASweep_RunsAtMostOncePerMinute()
    {
        _limiter.RecordFailure(Guid.NewGuid(), "old");

        // A sweep just before the pair turns old keeps it...
        _clock.Now += PasswordGuessLimiter.CountWindow - TimeSpan.FromSeconds(10);
        _limiter.RecordFailure(Guid.NewGuid(), "p");
        Assert.Equal(2, _limiter.Count);

        // ...and the next failure, twenty seconds later, finds the pair old but the sweep not yet due.
        _clock.Now += TimeSpan.FromSeconds(20);
        _limiter.RecordFailure(Guid.NewGuid(), "q");
        Assert.Equal(3, _limiter.Count);

        // A minute after the last sweep it is due, and the old pair goes.
        _clock.Now += TimeSpan.FromSeconds(41);
        _limiter.RecordFailure(Guid.NewGuid(), "r");
        Assert.Equal(3, _limiter.Count);
    }

    [Fact]
    public void FailuresOlderThanTheWindow_AreNotCountedWithNewOnes()
    {
        Fail(_account, "a", PasswordGuessLimiter.MaxFailures - 1);
        _clock.Now += PasswordGuessLimiter.CountWindow + TimeSpan.FromSeconds(1);

        Fail(_account, "a", 1);

        Assert.False(_limiter.IsBlocked(_account, "a"));
        Fail(_account, "a", PasswordGuessLimiter.MaxFailures - 2);
        Assert.False(_limiter.IsBlocked(_account, "a"));
        Fail(_account, "a", 1);
        Assert.True(_limiter.IsBlocked(_account, "a"));
    }

    [Fact]
    public void ThePairsKept_AreLimited_AndAKnownPairStillCounts()
    {
        var known = Guid.NewGuid();
        _limiter.RecordFailure(known, "a");
        for (var pair = 1; pair < PasswordGuessLimiter.MaxEntries; pair++)
        {
            _limiter.RecordFailure(Guid.NewGuid(), "x");
        }

        Assert.Equal(PasswordGuessLimiter.MaxEntries, _limiter.Count);

        _limiter.RecordFailure(Guid.NewGuid(), "y");
        Assert.Equal(PasswordGuessLimiter.MaxEntries, _limiter.Count);

        Fail(known, "a", PasswordGuessLimiter.MaxFailures - 1);
        Assert.True(_limiter.IsBlocked(known, "a"));
    }
}

/// <summary>One visitor is one key, however the address is written or rotated within what they were given.</summary>
public class ClientAddressTests
{
    [Theory]
    [InlineData("203.0.113.10", "203.0.113.10")]
    [InlineData("::ffff:203.0.113.10", "203.0.113.10")]
    [InlineData("2001:db8:1234:5678:aaaa:bbbb:cccc:dddd", "2001:db8:1234:5678::/64")]
    [InlineData("2001:db8:1234:5678:1:2:3:4", "2001:db8:1234:5678::/64")]
    [InlineData("::1", "::/64")]
    public void Normalize_GivesOneKeyPerVisitor(string address, string expected)
    {
        Assert.Equal(expected, HttpContextClientAddress.Normalize(IPAddress.Parse(address)));
    }

    [Fact]
    public void Normalize_KeepsTwoSubscribersApart()
    {
        Assert.NotEqual(
            HttpContextClientAddress.Normalize(IPAddress.Parse("2001:db8:1234:5678::1")),
            HttpContextClientAddress.Normalize(IPAddress.Parse("2001:db8:1234:5679::1")));
    }

    [Fact]
    public void NoAddress_IsNoKey()
    {
        Assert.Null(HttpContextClientAddress.Normalize(null));
    }
}

/// <summary>The two guarded paths that need a link from the mail.</summary>
public class PasswordGuessingMailTests : IDisposable
{
    private const string Guesser = "198.51.100.7";
    private const string Owner = "203.0.113.10";

    private readonly AccountHarness _app = new();

    public void Dispose() => _app.Dispose();

    private Task Confirm(string userId, string token, string password) => _app.InRequest(services =>
        services.GetRequiredService<IAccountRecoveryService>()
            .ConfirmEmailAsync(new ConfirmEmailDto { UserId = userId, Token = token, Password = password }));

    [Fact]
    public async Task ConfirmingTheAddress_IsGuardedTheSame_AndNotByTheAccount()
    {
        await _app.Register();
        var (userId, token) = AccountHarness.LinkIn((await _app.Deliver())[0], "confirm-email");

        _app.ClientAddress.Value = Guesser;
        for (var guess = 0; guess < PasswordGuessLimiter.MaxFailures; guess++)
        {
            await Assert.ThrowsAsync<AuthException>(() => Confirm(userId, token, "wrong-password-" + guess));
        }

        await Assert.ThrowsAsync<AuthException>(() => Confirm(userId, token, AccountHarness.Password));

        _app.ClientAddress.Value = Owner;
        await Confirm(userId, token, AccountHarness.Password);
    }

    /// <summary>
    /// A new password set through the link from the mail clears every address: whoever holds the link owns the
    /// account, and the sign-in they were refused for from this address is theirs to make.
    /// </summary>
    [Fact]
    public async Task ANewPasswordFromTheMail_ClearsTheRefusalOfEveryAddress()
    {
        await _app.Register();
        var (userId, token) = AccountHarness.LinkIn((await _app.Deliver())[0], "confirm-email");
        await Confirm(userId, token, AccountHarness.Password);

        _app.ClientAddress.Value = Guesser;
        for (var guess = 0; guess < PasswordGuessLimiter.MaxFailures; guess++)
        {
            await Assert.ThrowsAsync<AuthException>(() => _app.Login("wrong-password-" + guess));
        }

        await Assert.ThrowsAsync<AuthException>(() => _app.Login());

        _app.Ask(AccountMailKind.PasswordReset);
        var (resetUserId, resetToken) = AccountHarness.LinkIn(Assert.Single(await _app.Deliver()), "reset-password");
        await _app.InRequest(services => services.GetRequiredService<IAccountRecoveryService>()
            .ResetPasswordAsync(new ResetPasswordDto
            {
                UserId = resetUserId, Token = resetToken, NewPassword = AccountHarness.NewPassword
            }));

        Assert.NotNull((await _app.Login(AccountHarness.NewPassword)).Token);
    }
}
