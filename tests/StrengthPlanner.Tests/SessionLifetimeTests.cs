using System.Text.RegularExpressions;
using StrengthPlanner.Application.Security;
using StrengthPlanner.Infrastructure.Authentication;

namespace StrengthPlanner.Tests;

/// <summary>
/// The two limits of a sign-in: the client signs out after an hour without a touch, and the server
/// ends a session that has not been refreshed for that hour plus one access token. The server must
/// never be the one that ends first, or a lifter the phone still counts as active is thrown out with
/// no message to say why.
/// </summary>
public class SessionLifetimeTests
{
    [Fact]
    public void TheDefaults_CanRun()
    {
        Assert.Null(new JwtSettings().LifetimeProblem());
        Assert.Equal(15, new JwtSettings().ExpiryMinutes);
        Assert.Equal(75, new JwtSettings().RefreshIdleMinutes);
    }

    /// <summary>
    /// The shape of an `.env` made before the idle sign-out: a 60-minute access token. The session
    /// would then end up to 60 minutes after the last request with the phone still counting it active.
    /// The API refuses to start instead, and the guide says how to fix the file.
    /// </summary>
    [Fact]
    public void AnHourLongAccessToken_WithTheDefaultSession_IsRefused()
    {
        var settings = new JwtSettings { ExpiryMinutes = 60 };

        var problem = settings.LifetimeProblem();

        Assert.NotNull(problem);
        Assert.Contains("RefreshIdleMinutes", problem, StringComparison.Ordinal);
        Assert.Contains("120", problem, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(15, 74, false)]
    [InlineData(15, 75, true)]
    [InlineData(5, 65, true)]
    [InlineData(15, 60 * 24, true)]
    [InlineData(0, 75, false)]
    [InlineData(-1, 75, false)]
    public void ASession_MustOutliveTheIdleHourByOneAccessToken(int accessMinutes, int idleMinutes, bool valid)
    {
        var settings = new JwtSettings { ExpiryMinutes = accessMinutes, RefreshIdleMinutes = idleMinutes };

        Assert.Equal(valid, settings.LifetimeProblem() is null);
    }

    /// <summary>
    /// The client's limit lives in TypeScript and the server's is derived from it here. Nothing else
    /// connects the two, so this test reads the client constant from its source file. When the
    /// source is not available (a packaged build), the test says nothing.
    /// </summary>
    [Fact]
    public void TheClientSignsOutAfterTheSameHourTheServerCountsOn()
    {
        var root = FindRepositoryRoot();
        if (root is null)
        {
            return;
        }

        var source = File.ReadAllText(
            Path.Combine(root, "strength-planner-web", "src", "app", "core", "auth", "idle-sign-out.ts"));
        var match = Regex.Match(source, @"export const IDLE_SIGN_OUT_MINUTES = (\d+);");

        Assert.True(match.Success, "idle-sign-out.ts više ne izvozi IDLE_SIGN_OUT_MINUTES kao broj.");
        Assert.Equal(RefreshTokenPolicy.SignOutAfterIdleMinutes, int.Parse(match.Groups[1].Value));
    }

    private static string? FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "StrengthPlanner.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }
}
