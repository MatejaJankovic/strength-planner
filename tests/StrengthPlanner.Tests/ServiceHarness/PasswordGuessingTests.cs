using Microsoft.Extensions.DependencyInjection;
using StrengthPlanner.Application.DTOs.Auth;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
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
    public void ManyPairs_AreForgottenOnceTheyAreOldAndNotBlocked()
    {
        for (var pair = 0; pair < 1500; pair++)
        {
            _limiter.RecordFailure(Guid.NewGuid(), "a");
        }

        _clock.Now += TimeSpan.FromHours(25);
        _limiter.RecordFailure(_account, "a");

        // The sweep is not observable except through memory; what is observable is that nothing broke and the
        // fresh pair counts from one.
        Fail(_account, "a", PasswordGuessLimiter.MaxFailures - 2);
        Assert.False(_limiter.IsBlocked(_account, "a"));
        Fail(_account, "a", 1);
        Assert.True(_limiter.IsBlocked(_account, "a"));
    }
}
