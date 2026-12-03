using StrengthPlanner.Application.DTOs.Auth;

namespace StrengthPlanner.Application.Interfaces;

public interface IPasskeyService
{
    /// <summary>Whether this server is set up for passkeys.</summary>
    bool Enabled { get; }

    /// <summary>A challenge for signing in; no account is named, the device offers the ones it holds.</summary>
    Task<PasskeyOptionsDto> SignInOptionsAsync();

    Task<AuthResponseDto> SignInAsync(PasskeyAnswerDto dto);

    Task<IReadOnlyList<PasskeyDto>> ListAsync(Guid userId);

    /// <summary>A challenge for adding a device to the account, after the password is checked.</summary>
    Task<PasskeyOptionsDto> CreationOptionsAsync(Guid userId, PasskeyCreationRequestDto dto);

    Task<PasskeyDto> CreateAsync(Guid userId, NewPasskeyDto dto);

    /// <summary>False when the account has no such device.</summary>
    Task<bool> DeleteAsync(Guid userId, string passkeyId);
}
