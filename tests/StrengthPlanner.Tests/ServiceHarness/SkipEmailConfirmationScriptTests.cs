using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace StrengthPlanner.Tests.ServiceHarness;

/// <summary>
/// <c>deploy/skip-email-confirmation.sql</c> is how the operator lets in one person whose confirmation
/// message does not arrive, without switching mail off for everybody. It is run here against accounts made
/// by the real registration.
/// </summary>
public class SkipEmailConfirmationScriptTests : IDisposable
{
    private const string Other = "other@example.test";

    private readonly AccountHarness _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task TheScript_LetsInThatAccountOnly_AndTheCleanupLeavesIt()
    {
        await _app.Register();
        await _app.Register(Other);

        Assert.Equal(1, await Run(AccountHarness.Email.ToUpperInvariant()));

        Assert.NotEmpty((await _app.Login()).Token);
        await Assert.ThrowsAnyAsync<Exception>(() => _app.Login(email: Other));

        _app.Clock.Now += TimeSpan.FromDays(30);
        Assert.Equal(1, await _app.NewCleanup().DeleteExpiredAsync(CancellationToken.None));
        await using var db = _app.Database.NewContext();
        var left = db.Users.AsNoTracking().Select(user => user.Email).ToList();
        Assert.Contains(AccountHarness.Email, left);
        Assert.DoesNotContain(Other, left);
    }

    [Fact]
    public async Task TheScript_ChangesNothing_WhenNoAccountIsWaiting()
    {
        await _app.Register();
        Assert.Equal(1, await Run(AccountHarness.Email));

        Assert.Equal(0, await Run(AccountHarness.Email));
        Assert.Equal(0, await Run("nobody@example.test"));
    }

    private async Task<int> Run(string email)
    {
        var script = File.ReadAllText(RepositoryFile("deploy", "skip-email-confirmation.sql"));

        // psql puts the value in as a quoted literal where `:'email'` stands; here it is a parameter.
        Assert.Contains(":'email'", script);
        await using var db = _app.Database.NewContext();
        return await db.Database.ExecuteSqlRawAsync(
            script.Replace(":'email'", "@email"), new SqliteParameter("@email", email));
    }

    private static string RepositoryFile(params string[] parts)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(parts.Prepend(directory.FullName).ToArray());
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException($"{string.Join('/', parts)} was not found.");
    }
}
