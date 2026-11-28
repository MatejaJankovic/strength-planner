namespace StrengthPlanner.Application.Interfaces;

public enum AccountMailKind
{
    PasswordReset,
    Confirmation,

    /// <summary>Someone tried to register an address that already has an account.</summary>
    AlreadyRegistered,

    PasswordChanged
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
}
