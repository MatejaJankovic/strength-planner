using StrengthPlanner.Application.DTOs.Auth;

namespace StrengthPlanner.Application.Interfaces;

public interface IAuthService
{
    /// <summary>
    /// Kreira nalog i profil. Vraća prijavu, ili <c>null</c> kada adresu prvo treba potvrditi preko linka
    /// iz poruke (pošta je podešena). Isti <c>null</c> dobija i zauzeta adresa.
    /// </summary>
    Task<AuthResponseDto?> RegisterAsync(RegisterDto dto);

    /// <summary>Proverava kredencijale i vraća JWT.</summary>
    Task<AuthResponseDto> LoginAsync(LoginDto dto);

    /// <summary>
    /// Zamenjuje token za obnavljanje za nov par tokena. <c>null</c> kada više nikoga ne
    /// prijavljuje: nepoznat, istekao, već zamenjen ili izdat pre promene lozinke.
    /// </summary>
    Task<AuthResponseDto?> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    /// <summary>Odjavljuje uređaj koji drži ovaj token. Nepoznat token se zanemaruje.</summary>
    Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default);

    /// <summary>Vraća trenutnog korisnika po Id-u iz tokena (null ako ne postoji).</summary>
    Task<CurrentUserDto?> GetCurrentUserAsync(Guid userId);

    /// <summary>Menja profil ulogovanog korisnika i vraća ažurirano stanje.</summary>
    Task<CurrentUserDto> UpdateProfileAsync(Guid userId, UpdateProfileDto dto);

    /// <summary>
    /// Menja lozinku ulogovanog korisnika i vraća nove tokene. Svi ranije izdati prestaju da
    /// važe, na svim uređajima.
    /// </summary>
    Task<AuthResponseDto> ChangePasswordAsync(Guid userId, ChangePasswordDto dto);

    /// <summary>
    /// Postavlja sliku profila. Tip se utvrđuje iz sadržaja, a ne iz zaglavlja zahteva.
    /// </summary>
    /// <exception cref="Exceptions.AuthException">
    /// Sadržaj je prazan, veći od dopuštenog, ili nije podržana slika.
    /// </exception>
    Task<CurrentUserDto> SetAvatarAsync(Guid userId, byte[] content);

    /// <summary>
    /// Vraća sliku profila i njen tip, ili <c>null</c> ako korisnik nema sliku.
    /// </summary>
    Task<AvatarDto?> GetAvatarAsync(Guid userId);

    /// <summary>Uklanja sliku profila.</summary>
    Task<CurrentUserDto> RemoveAvatarAsync(Guid userId);

    /// <summary>
    /// Asks for the address of the account to be changed: the new address gets a link, the current one a warning.
    /// A new address that belongs to another account is answered the same way and gets nothing.
    /// </summary>
    /// <exception cref="Exceptions.AuthException">
    /// The password is not the account's, or the new address is the one it already has.
    /// </exception>
    /// <exception cref="Exceptions.MailNotConfiguredException">The server has no mail.</exception>
    Task RequestEmailChangeAsync(Guid userId, ChangeEmailDto dto);

    /// <summary>Drops a change of address that waits for confirmation. Nothing waiting is not an error.</summary>
    Task CancelEmailChangeAsync(Guid userId);

    /// <summary>
    /// Nepovratno briše nalog i sve podatke u njemu.
    /// </summary>
    /// <exception cref="Exceptions.AuthException">
    /// Lozinka nije ispravna, ili potvrdna reč ne odgovara.
    /// </exception>
    Task DeleteAccountAsync(Guid userId, DeleteAccountDto dto);
}
