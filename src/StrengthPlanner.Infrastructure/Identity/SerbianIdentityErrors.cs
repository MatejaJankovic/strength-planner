using Microsoft.AspNetCore.Identity;

namespace StrengthPlanner.Infrastructure.Identity;

/// <summary>
/// What Identity says when it refuses, in the language of the screens that print it. Only the refusals this application
/// can reach are here: the rules about digits and capitals are off, and there are no roles, lockouts or recovery codes.
///
/// The address is the user name too, so both rules speak about the address.
/// </summary>
public sealed class SerbianIdentityErrors : IdentityErrorDescriber
{
    private const string AddressTaken = "Ta adresa je već u upotrebi.";

    public override IdentityError DefaultError() => Say(nameof(DefaultError), "Izmena nije sačuvana. Pokušaj ponovo.");

    public override IdentityError ConcurrencyFailure() =>
        Say(nameof(ConcurrencyFailure), "Nalog je u međuvremenu izmenjen. Osveži ekran i pokušaj ponovo.");

    public override IdentityError PasswordMismatch() => Say(nameof(PasswordMismatch), "Lozinka nije ispravna.");

    public override IdentityError InvalidToken() => Say(nameof(InvalidToken), "Link nije ispravan ili je istekao.");

    public override IdentityError InvalidUserName(string? userName) => Say(
        nameof(InvalidUserName),
        "Email adresa sme da ima samo slova engleske abecede, cifre i znakove - . _ @ +");

    public override IdentityError InvalidEmail(string? email) => Say(nameof(InvalidEmail), "Email adresa nije ispravna.");

    public override IdentityError DuplicateUserName(string userName) => Say(nameof(DuplicateUserName), AddressTaken);

    public override IdentityError DuplicateEmail(string email) => Say(nameof(DuplicateEmail), AddressTaken);

    public override IdentityError PasswordTooShort(int length) =>
        Say(nameof(PasswordTooShort), $"Lozinka mora da ima bar {length} karaktera.");

    private static IdentityError Say(string code, string description) => new() { Code = code, Description = description };
}
