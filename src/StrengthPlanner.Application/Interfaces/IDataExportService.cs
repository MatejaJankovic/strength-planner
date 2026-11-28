namespace StrengthPlanner.Application.Interfaces;

/// <summary>The copy of their data a lifter can take.</summary>
public interface IDataExportService
{
    /// <summary>
    /// Everything stored about the account, as named sections of rows. Secrets that only serve the sign-in
    /// (the password hash, the security stamp, token hashes) are not data about the lifter and are left out.
    /// </summary>
    /// <exception cref="Exceptions.AuthException">The account does not exist.</exception>
    Task<IReadOnlyDictionary<string, object>> ExportAsync(Guid userId, CancellationToken cancellationToken = default);
}
