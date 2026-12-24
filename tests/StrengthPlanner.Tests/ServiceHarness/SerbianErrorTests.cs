using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using StrengthPlanner.Application.Exceptions;
using StrengthPlanner.Infrastructure.Identity;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// Identity's own refusals are printed on the screen as they come, and they came in English.
/// </summary>
public class SerbianErrorTests
{
    /// <summary>The registration screen takes an apostrophe in an address, and Identity does not take it in a user name.</summary>
    [Fact]
    public async Task AnAddressIdentityDoesNotTake_IsRefusedInSerbian()
    {
        using var harness = new AccountHarness();

        var refusal = await Assert.ThrowsAsync<AuthException>(() => harness.Register("o'neil@example.test"));

        Assert.Equal(
            "Email adresa sme da ima samo slova engleske abecede, cifre i znakove - . _ @ +",
            Assert.Single(refusal.Errors));
    }

    /// <summary>
    /// Through the manager the application is given, so the describer has to be registered and not only written.
    /// </summary>
    [Fact]
    public async Task EveryRefusalTheApplicationCanReach_IsInSerbian()
    {
        using var harness = new AccountHarness();
        await harness.Register("taken@example.test");

        var (taken, weak, describer) = await harness.InRequest(async services =>
        {
            var users = services.GetRequiredService<UserManager<ApplicationUser>>();
            return (
                await users.CreateAsync(Account("taken@example.test"), AccountHarness.Password),
                await users.CreateAsync(Account("new@example.test"), "kratka"),
                users.ErrorDescriber);
        });

        Assert.All(taken.Errors, error => Assert.Equal("Ta adresa je već u upotrebi.", error.Description));
        Assert.Equal("Lozinka mora da ima bar 10 karaktera.", Assert.Single(weak.Errors).Description);
        Assert.Equal("Lozinka nije ispravna.", describer.PasswordMismatch().Description);
        Assert.Equal("Link nije ispravan ili je istekao.", describer.InvalidToken().Description);
        Assert.Equal(
            "Nalog je u međuvremenu izmenjen. Osveži ekran i pokušaj ponovo.", describer.ConcurrencyFailure().Description);
        Assert.Equal("Email adresa nije ispravna.", describer.InvalidEmail("a").Description);
        Assert.Equal("Izmena nije sačuvana. Pokušaj ponovo.", describer.DefaultError().Description);
    }

    private static ApplicationUser Account(string email) => new() { UserName = email, Email = email };

    /// <summary>
    /// Two registrations of one address at once, on an installation without mail. The second is refused by Identity, whose
    /// message names the address as taken; registration otherwise never says that.
    /// </summary>
    [Fact]
    public async Task ARaceForOneAddress_DoesNotSayThatItIsTaken()
    {
        var racer = new RegistersMeanwhile();
        using var harness = new AccountHarness(mailEnabled: false, services =>
            services.AddScoped<IPasswordValidator<ApplicationUser>>(_ => racer));
        racer.Database = harness.Database;

        var refusal = await Assert.ThrowsAsync<AuthException>(() => harness.Register());

        Assert.StartsWith("Registracija nije uspela.", Assert.Single(refusal.Errors));
    }

    /// <summary>The password is checked after the search for the address and before Identity's own check of it.</summary>
    private sealed class RegistersMeanwhile : IPasswordValidator<ApplicationUser>
    {
        public SqliteDatabase? Database { get; set; }

        public async Task<IdentityResult> ValidateAsync(
            UserManager<ApplicationUser> manager, ApplicationUser user, string? password)
        {
            await using var db = Database!.NewContext();
            db.Users.Add(new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = user.Email,
                NormalizedUserName = manager.NormalizeName(user.Email),
                Email = user.Email,
                NormalizedEmail = manager.NormalizeEmail(user.Email),
                SecurityStamp = Guid.NewGuid().ToString()
            });
            await db.SaveChangesAsync();
            return IdentityResult.Success;
        }
    }
}
