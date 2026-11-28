using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StrengthPlanner.Application.DTOs.Auth;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Application.Interfaces;
using StrengthPlanner.Application.Security;
using StrengthPlanner.Domain.Entities;
using StrengthPlanner.Infrastructure.Identity;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// A new account confirms its address before it can be used, when this server sends mail, and nothing
/// changes when it does not.
/// </summary>
public class EmailConfirmationTests : IDisposable
{
    private readonly AccountHarness _mail = new();
    private readonly AccountHarness _noMail = new(mailEnabled: false);

    public void Dispose()
    {
        _mail.Dispose();
        _noMail.Dispose();
    }

    private static ApplicationUser Account(AccountHarness harness, string email = AccountHarness.Email)
    {
        using var db = harness.Database.NewContext();
        return db.Users.AsNoTracking().Single(user => user.Email == email);
    }

    private static Task Confirm(AccountHarness harness, string userId, string token) => harness.InRequest(services =>
        services.GetRequiredService<IAccountRecoveryService>()
            .ConfirmEmailAsync(new ConfirmEmailDto { UserId = userId, Token = token }));

    [Fact]
    public async Task WithoutMail_RegistrationSignsInAndAsksForNoConfirmation()
    {
        var registered = await _noMail.Register();

        Assert.NotNull(registered);
        Assert.Null(Account(_noMail).EmailConfirmationRequestedAtUtc);
        Assert.NotEmpty((await _noMail.Login()).Token);
        Assert.Empty(await _noMail.Deliver());
    }

    [Fact]
    public async Task WithMail_RegistrationSignsNobodyIn_AndSendsTheLinkToTheStoredAddress()
    {
        var registered = await _mail.Register("Lifter@Example.Test");

        Assert.Null(registered);
        Assert.Equal(
            _mail.Clock.Now.UtcDateTime, Account(_mail, "Lifter@Example.Test").EmailConfirmationRequestedAtUtc);
        await using (var db = _mail.Database.NewContext())
        {
            Assert.Empty(db.LoginSessions);
        }

        var message = Assert.Single(await _mail.Deliver());
        Assert.Equal("Lifter@Example.Test", message.To);
        Assert.Equal(
            Account(_mail, "Lifter@Example.Test").Id,
            Guid.Parse(AccountHarness.LinkIn(message, "confirm-email").UserId));
        // Ime koje je korisnik izabrao ne sme da stigne u poruku na tuđu adresu.
        Assert.DoesNotContain("Lifter Display Name", message.Body);
    }

    [Fact]
    public async Task AnUnconfirmedAccount_CannotSignIn_UntilItsLinkIsFollowed()
    {
        await _mail.Register();
        var (userId, token) = AccountHarness.LinkIn((await _mail.Deliver())[0], "confirm-email");

        await Assert.ThrowsAsync<EmailNotConfirmedException>(() => _mail.Login());
        await Confirm(_mail, userId, token);

        Assert.True(Account(_mail).EmailConfirmed);
        Assert.NotEmpty((await _mail.Login()).Token);
    }

    /// <summary>The refusal is told only to someone who knows the password.</summary>
    [Fact]
    public async Task AWrongPassword_SaysNothingAboutConfirmation()
    {
        await _mail.Register();

        var refusal = await Assert.ThrowsAsync<AuthException>(() => _mail.Login("not-the-password-of-it"));

        Assert.IsNotType<EmailNotConfirmedException>(refusal);
    }

    [Fact]
    public async Task FollowingTheLinkTwice_IsNotAnError()
    {
        await _mail.Register();
        var (userId, token) = AccountHarness.LinkIn((await _mail.Deliver())[0], "confirm-email");

        await Confirm(_mail, userId, token);
        await Confirm(_mail, userId, token);

        Assert.True(Account(_mail).EmailConfirmed);
    }

    [Theory]
    [InlineData("not-base64-%%%")]
    [InlineData("bm90LWEtdG9rZW4")]
    public async Task ABrokenToken_IsRefused(string token)
    {
        await _mail.Register();

        await Assert.ThrowsAsync<AuthException>(() => Confirm(_mail, Account(_mail).Id.ToString(), token));

        Assert.False(Account(_mail).EmailConfirmed);
    }

    /// <summary>
    /// The body the browser sends, read the way the API reads it, from the values in the link. A typed
    /// identifier here refused the link's own format, which only the running app showed.
    /// </summary>
    [Fact]
    public async Task TheValuesOfALink_AreAcceptedAsTheBrowserSendsThem()
    {
        await _mail.Register();
        var (userId, token) = AccountHarness.LinkIn((await _mail.Deliver())[0], "confirm-email");

        var body = JsonSerializer.Deserialize<ConfirmEmailDto>(
            $$"""{"userId":"{{userId}}","token":"{{token}}"}""",
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        await _mail.InRequest(services =>
            services.GetRequiredService<IAccountRecoveryService>().ConfirmEmailAsync(body));

        Assert.True(Account(_mail).EmailConfirmed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-id")]
    [InlineData("0f8fad5bd9cb469fa165708867cd0b4")]
    public async Task ABrokenId_IsRefusedAsABrokenLink(string userId)
    {
        var refusal = await Assert.ThrowsAsync<AuthException>(() => Confirm(_mail, userId, "bm90LWEtdG9rZW4"));

        Assert.Equal(new[] { "Link nije ispravan ili je istekao. Zatraži novu poruku." }, refusal.Errors);
    }

    [Fact]
    public async Task ALinkOfOneAccount_DoesNotConfirmAnother()
    {
        await _mail.Register();
        await _mail.Register("other@example.test");
        var (_, token) = AccountHarness.LinkIn((await _mail.Deliver())[0], "confirm-email");

        await Assert.ThrowsAsync<AuthException>(
            () => Confirm(_mail, Account(_mail, "other@example.test").Id.ToString(), token));
        await Assert.ThrowsAsync<AuthException>(() => Confirm(_mail, Guid.NewGuid().ToString(), token));
    }

    /// <summary>An address that is taken gets the same answer, and its owner is told by mail.</summary>
    [Fact]
    public async Task RegisteringATakenAddress_AnswersTheSame_AndChangesNothing()
    {
        await _mail.Register();
        await _mail.Deliver();
        _mail.Clock.Now += TimeSpan.FromMinutes(5);

        var again = await _mail.Register(password: AccountHarness.NewPassword);

        Assert.Null(again);
        await using (var db = _mail.Database.NewContext())
        {
            Assert.Single(db.Users.Where(user => user.Email == AccountHarness.Email));
        }

        var message = Assert.Single(await _mail.Deliver());
        Assert.Contains($"{AccountHarness.BaseUrl}/forgot-password", message.Body);
        Assert.DoesNotContain("token=", message.Body);
        // Stara lozinka i dalje važi, nova ne.
        await Assert.ThrowsAsync<EmailNotConfirmedException>(() => _mail.Login());
    }

    [Fact]
    public async Task WithoutMail_ATakenAddressIsStillOneGeneralRefusal()
    {
        await _noMail.Register();

        await Assert.ThrowsAsync<AuthException>(() => _noMail.Register());
    }

    /// <summary>Turning mail on later must not lock out accounts nobody ever asked to confirm.</summary>
    [Fact]
    public async Task AnAccountThatWasNeverAsked_SignsIn_AndGetsNoConfirmationMessage()
    {
        await _mail.Register();
        await using (var db = _mail.Database.NewContext())
        {
            await db.Users.Where(user => user.Email == AccountHarness.Email)
                .ExecuteUpdateAsync(set => set.SetProperty(
                    user => user.EmailConfirmationRequestedAtUtc, (DateTime?)null));
        }

        await _mail.Deliver();
        _mail.Clock.Now += TimeSpan.FromMinutes(5);

        Assert.NotEmpty((await _mail.Login()).Token);
        _mail.Ask(AccountMailKind.Confirmation);
        Assert.Empty(await _mail.Deliver());
    }

    [Fact]
    public async Task AskingAgain_SendsANewLink_OnlyWhileUnconfirmed()
    {
        await _mail.Register();
        var (userId, token) = AccountHarness.LinkIn((await _mail.Deliver())[0], "confirm-email");
        _mail.Clock.Now += AccountMailPolicy.CooldownPerAccount;

        _mail.Ask(AccountMailKind.Confirmation);
        Assert.Single(await _mail.Deliver());

        await Confirm(_mail, userId, token);
        _mail.Clock.Now += AccountMailPolicy.CooldownPerAccount;
        _mail.Ask(AccountMailKind.Confirmation);
        Assert.Empty(await _mail.Deliver());
    }

    [Fact]
    public async Task AnAccountNeverConfirmed_IsDeletedAfterTheStatedTime_WithWhatItOwns()
    {
        await _mail.Register("expired@example.test");
        var expired = Account(_mail, "expired@example.test").Id;
        await using (var db = _mail.Database.NewContextFor(expired))
        {
            db.UserWorkoutTemplates.Add(new UserWorkoutTemplate { Id = Guid.NewGuid(), UserId = expired, Name = "t" });
            db.Exercises.Add(new Exercise
            {
                Id = Guid.NewGuid(), Name = "own", Equipment = "Barbell", IsCustom = true, CreatedByUserId = expired
            });
            await db.SaveChangesAsync();
        }

        await _mail.Register("confirmed@example.test");
        var confirmation = (await _mail.Deliver()).Single(message => message.To == "confirmed@example.test");
        var (userId, token) = AccountHarness.LinkIn(confirmation, "confirm-email");
        await Confirm(_mail, userId, token);

        _mail.Clock.Now += AccountMailPolicy.UnconfirmedAccountLifetime - TimeSpan.FromMinutes(1);
        await _mail.Register("recent@example.test");
        Assert.Equal(0, await _mail.NewCleanup().DeleteExpiredAsync(CancellationToken.None));

        _mail.Clock.Now += TimeSpan.FromMinutes(2);
        Assert.Equal(1, await _mail.NewCleanup().DeleteExpiredAsync(CancellationToken.None));

        await using var after = _mail.Database.NewContext();
        Assert.False(after.Users.Any(user => user.Id == expired));
        Assert.False(after.UserWorkoutTemplates.IgnoreQueryFilters().Any(template => template.UserId == expired));
        Assert.False(after.Exercises.IgnoreQueryFilters().Any(exercise => exercise.CreatedByUserId == expired));
        Assert.True(after.Users.Any(user => user.Email == "confirmed@example.test"));
        Assert.True(after.Users.Any(user => user.Email == "recent@example.test"));
        // Nalog koji potvrda nikad nije ni tražena (nalog probnog sklopa) ostaje.
        Assert.True(after.Users.Any(user => user.Id == _mail.Database.UserId));
    }

    [Fact]
    public async Task WhileMailIsOff_NothingIsDeleted()
    {
        await _noMail.Register();
        await using (var db = _noMail.Database.NewContext())
        {
            await db.Users.Where(user => user.Email == AccountHarness.Email)
                .ExecuteUpdateAsync(set => set.SetProperty(
                    user => user.EmailConfirmationRequestedAtUtc, _noMail.Clock.Now.UtcDateTime));
        }

        _noMail.Clock.Now += TimeSpan.FromDays(30);

        Assert.Equal(0, await _noMail.NewCleanup().DeleteExpiredAsync(CancellationToken.None));
        Assert.NotEmpty((await _noMail.Login()).Token);
    }
}
