namespace StrengthPlanner.Application.Interfaces;

/// <summary>
/// The network address the current request came from, as the application sees it after the proxy in front has been
/// accounted for. Used to count wrong passwords per address, so that someone guessing from elsewhere cannot lock the
/// owner of an account out of it.
/// </summary>
public interface IClientAddress
{
    /// <summary>The address, or null where there is none (a background job, a test).</summary>
    string? Value { get; }
}
