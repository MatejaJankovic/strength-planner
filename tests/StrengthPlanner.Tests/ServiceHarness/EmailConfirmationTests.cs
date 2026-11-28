using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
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

    private static Task<string> Confirm(
        AccountHarness harness, string userId, string token, string password = AccountHarness.Password) =>
        harness.InRequest(services => services.GetRequiredService<IAccountRecoveryService>()
            .ConfirmEmailAsync(new ConfirmEmailDto { UserId = userId, Token = token, Password = password }));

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

        await Assert.ThrowsAsync<AuthException>(() => _mail.Login());
        Assert.Equal(AccountHarness.Email, await Confirm(_mail, userId, token));

        Assert.True(Account(_mail).EmailConfirmed);
        Assert.NotEmpty((await _mail.Login()).Token);
    }

    /// <summary>
    /// Registering a free address and a taken one, then signing in with the chosen password, must look the
    /// same; a different answer for the unconfirmed account would say which it was.
    /// </summary>
    [Fact]
    public async Task SigningInAfterRegistering_DoesNotTellAFreeAddressFromATakenOne()
    {
        await _mail.Register("taken@example.test");

        await _mail.Register("free@example.test", AccountHarness.NewPassword);
        await _mail.Register("taken@example.test", AccountHarness.NewPassword);

        var free = await Assert.ThrowsAsync<AuthException>(
            () => _mail.Login(AccountHarness.NewPassword, "free@example.test"));
        var taken = await Assert.ThrowsAsync<AuthException>(
            () => _mail.Login(AccountHarness.NewPassword, "taken@example.test"));
        Assert.Equal(taken.GetType(), free.GetType());
        Assert.Equal(taken.Errors, free.Errors);
    }

    /// <summary>
    /// A locked account must cost one password hash like any other refusal, or the time would say that the
    /// address already had an account with another password.
    /// </summary>
    [Fact]
    public async Task ALockedAccount_CostsAHashLikeEveryOtherRefusal()
    {
        var hasher = new CountingHasher();
        using var app = new AccountHarness(configure: services =>
            services.AddSingleton<IPasswordHasher<ApplicationUser>>(hasher));
        await app.Register();
        for (var attempt = 0; attempt < 5; attempt++)
            await Assert.ThrowsAsync<AuthException>(() => app.Login("not-the-password-of-it"));
        var before = hasher.Operations;

        await Assert.ThrowsAsync<AuthException>(() => app.Login("not-the-password-of-it"));

        Assert.Equal(before + 1, hasher.Operations);
    }

    private sealed class CountingHasher : IPasswordHasher<ApplicationUser>
    {
        private readonly PasswordHasher<ApplicationUser> _inner = new();

        public int Operations { get; private set; }

        public string HashPassword(ApplicationUser user, string password)
        {
            Operations++;
            return _inner.HashPassword(user, password);
        }

        public PasswordVerificationResult VerifyHashedPassword(
            ApplicationUser user, string hashedPassword, string providedPassword)
        {
            Operations++;
            return _inner.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }

    /// <summary>
    /// Someone registered another person's address. Its owner pressing the confirmation button must not
    /// activate a password they never chose.
    /// </summary>
    [Fact]
    public async Task TheLinkAlone_DoesNotConfirm_WithoutTheAccountsPassword()
    {
        await _mail.Register();
        var (userId, token) = AccountHarness.LinkIn((await _mail.Deliver())[0], "confirm-email");

        var refusal = await Assert.ThrowsAsync<AuthException>(
            () => Confirm(_mail, userId, token, AccountHarness.NewPassword));

        Assert.Contains("Lozinka nije tačna", Assert.Single(refusal.Errors));
        Assert.False(Account(_mail).EmailConfirmed);
    }

    [Fact]
    public async Task GuessingThePasswordOnTheConfirmationPage_LocksTheAccountToo()
    {
        await _mail.Register();
        var (userId, token) = AccountHarness.LinkIn((await _mail.Deliver())[0], "confirm-email");

        for (var attempt = 0; attempt < 5; attempt++)
            await Assert.ThrowsAsync<AuthException>(() => Confirm(_mail, userId, token, "not-the-password-of-it"));

        await Assert.ThrowsAsync<AuthException>(() => Confirm(_mail, userId, token));
        Assert.False(Account(_mail).EmailConfirmed);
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
            $$"""{"userId":"{{userId}}","token":"{{token}}","password":"{{AccountHarness.Password}}"}""",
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
        var (firstId, firstToken) = AccountHarness.LinkIn((await _mail.Deliver())[0], "confirm-email");
        await Confirm(_mail, firstId, firstToken);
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
        Assert.NotEmpty((await _mail.Login()).Token);
        await Assert.ThrowsAsync<AuthException>(() => _mail.Login(AccountHarness.NewPassword));
    }

    /// <summary>The owner who lost the first message and registers again gets a link, not only advice.</summary>
    [Fact]
    public async Task RegisteringAnUnconfirmedAddressAgain_SendsItsConfirmationLink()
    {
        await _mail.Register();
        await _mail.Deliver();

        await _mail.Register(password: AccountHarness.NewPassword);
        var message = Assert.Single(await _mail.Deliver());

        var (userId, token) = AccountHarness.LinkIn(message, "confirm-email");
        Assert.Contains($"{AccountHarness.BaseUrl}/forgot-password", message.Body);
        // Nova lozinka nije upisana: potvrđuje samo prva.
        await Assert.ThrowsAsync<AuthException>(() => Confirm(_mail, userId, token, AccountHarness.NewPassword));
        await Confirm(_mail, userId, token);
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

    /// <summary>
    /// Mail was on at registration, then off while the account was used, then on again. The account has its
    /// training in it by then and must not be removed as one nobody ever got into.
    /// </summary>
    [Fact]
    public async Task AnAccountUsedWhileMailWasOff_IsNotDeletedWhenMailReturns()
    {
        await _mail.Register();
        _mail.MailEnabled = false;
        Assert.NotEmpty((await _mail.Login()).Token);
        _mail.MailEnabled = true;
        _mail.Clock.Now += TimeSpan.FromDays(30);

        Assert.Equal(0, await _mail.NewCleanup().DeleteExpiredAsync(CancellationToken.None));

        Assert.Null(Account(_mail).EmailConfirmationRequestedAtUtc);
        Assert.NotEmpty((await _mail.Login()).Token);
    }

    /// <summary>Two registrations of one address that both pass the check: the second meets the index.</summary>
    [Fact]
    public async Task ARegistrationThatLosesARace_AnswersLikeAnyTakenAddress()
    {
        var racer = new SecondRegistration();
        using var app = new AccountHarness(configure: services =>
            services.AddScoped(_ => racer.Database!.NewContext(racer)));
        racer.Database = app.Database;

        Assert.Null(await app.Register());

        await using var db = app.Database.NewContext();
        Assert.Single(db.Users.Where(user => user.Email == AccountHarness.Email));
        Assert.Contains(await app.Deliver(), message => message.Subject == "Nalog već postoji");
    }

    /// <summary>Saves the same address from elsewhere just before the registration under test saves it.</summary>
    private sealed class SecondRegistration : SaveChangesInterceptor
    {
        private bool _done;

        public SqliteDatabase? Database { get; set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var added = eventData.Context!.ChangeTracker.Entries<ApplicationUser>()
                .FirstOrDefault(entry => entry.State == EntityState.Added);
            if (!_done && added is not null)
            {
                _done = true;
                await using var other = Database!.NewContext();
                other.Users.Add(new ApplicationUser
                {
                    Id = Guid.NewGuid(),
                    UserName = added.Entity.UserName,
                    NormalizedUserName = added.Entity.NormalizedUserName,
                    Email = added.Entity.Email,
                    NormalizedEmail = added.Entity.NormalizedEmail,
                    SecurityStamp = Guid.NewGuid().ToString()
                });
                await other.SaveChangesAsync(cancellationToken);
            }

            return result;
        }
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
