namespace StrengthPlanner.Application.Interfaces;

public enum AccountMailKind
{
    PasswordReset,
    Confirmation,

    /// <summary>Someone tried to register an address that already has an account.</summary>
    AlreadyRegistered,

    PasswordChanged,

    /// <summary>The link that confirms the new address of a change, sent to that new address.</summary>
    EmailChangeConfirmation,

    /// <summary>
    /// A change of address was asked for. Sent to the address the account has now, so its owner can act before
    /// the change is confirmed.
    /// </summary>
    EmailChangeRequested,

    /// <summary>The address was changed. Sent to the address the account had, which no longer signs in.</summary>
    EmailChanged
}

/// <summary>
/// Asks for a message about an account to be sent. The request path only hands the address over: the
/// account is looked up and the message sent later, so how long the request takes says nothing about
/// whether the address has an account.
/// </summary>
public interface IAccountMail
{
    /// <summary>False when this server has no mail configured. Nothing is queued then.</summary>
    bool Enabled { get; }

    void Queue(AccountMailKind kind, string email);

    /// <summary>
    /// Asks for a message about a known account to go to an address that is not the one stored on it: the new
    /// address of a change, or the old address after the change. The account is named, because the address may
    /// belong to no account at all.
    /// </summary>
    void Queue(AccountMailKind kind, Guid userId, string recipient);
}
