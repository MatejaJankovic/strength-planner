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
        Assert.Equal(240, new JwtSettings().RefreshIdleMinutes);
    }

    /// <summary>
    /// The shape of an `.env` made before the idle sign-out: a 60-minute access token. With the
    /// four-hour session it still starts, so an update that forgets to edit the file does not take
    /// the site down.
    /// </summary>
    [Fact]
    public void AnHourLongAccessToken_WithTheDefaultSession_CanRun()
    {
        Assert.Null(new JwtSettings { ExpiryMinutes = 60 }.LifetimeProblem());
    }

    /// <summary>
    /// A session shorter than the idle hour plus one access token would end while the phone still
    /// counts the lifter as active, with no message to say why. The API refuses to start instead.
    /// </summary>
    [Fact]
    public void ASessionTooShortForTheAccessToken_IsRefused()
    {
        var settings = new JwtSettings { ExpiryMinutes = 60, RefreshIdleMinutes = 75 };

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
    /// The default skew is five minutes, which made a 15-minute token good for twenty and broke the
    /// arithmetic above by exactly that much.
    /// </summary>
    [Fact]
    public void AnAccessToken_IsAcceptedForItsOwnLifetimeOnly()
    {
        var parameters = new JwtSettings { Key = new string('k', 48) }.ValidationParameters();

        Assert.Equal(TimeSpan.Zero, parameters.ClockSkew);
        Assert.True(parameters.ValidateLifetime);
    }

    /// <summary>
    /// The API has no test host, so whether <c>Program.cs</c> uses the two checks above is read from its
    /// source. Without this, deleting either line would leave the suite green.
    /// </summary>
    [Fact]
    public void TheApi_UsesTheseValidationParameters_AndRefusesToStartOnALifetimeProblem()
    {
        var root = FindRepositoryRoot();
        if (root is null)
        {
            return;
        }

        var program = File.ReadAllText(Path.Combine(root, "src", "StrengthPlanner.API", "Program.cs"));

        Assert.Contains("options.TokenValidationParameters = jwtSettings.ValidationParameters();", program, StringComparison.Ordinal);
        Assert.Contains("jwtSettings.LifetimeProblem()", program, StringComparison.Ordinal);
        Assert.DoesNotContain("new TokenValidationParameters", program, StringComparison.Ordinal);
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
