using System.Text.RegularExpressions;

namespace StrengthPlanner.Tests;

/// <summary>
/// No test may send a real message.
///
/// The mail service allows only a few messages a day (the owner's <c>MAIL_DAILY_LIMIT</c> is 9, and past 300 a month
/// it is paid), and a test that reached it would spend them on nothing. Every test that sends uses a server on this
/// machine (<c>FakeSmtpServer</c>) or a list that records what would have been sent. This reads the sources of the
/// tests and fails when one names a host that is not this machine or a made-up name, or the name of a mail service,
/// or reads the settings a developer or the server keeps for the real one.
/// </summary>
public class NoRealMailInTestsTests
{
    private static readonly Regex HostAssignment = new(
        @"(?:Host\s*=\s*""(?<host>[^""]*)""|""Host"",\s*""(?<host>[^""]*)""|Mail:Host""\]\s*=\s*""(?<host>[^""]*)"")",
        RegexOptions.Compiled);

    private static readonly string[] ForbiddenNames =
    {
        "scaleway", "resend.com", "brevo", "mailjet", "sendgrid", "smtp.tem", "smtp-relay", "amazonses", "mailgun"
    };

    private static readonly string[] ForbiddenSettingsSources =
    {
        "AddUserSecrets", "MAIL_HOST", "MAIL_PASSWORD", "Mail__Host", "Mail__Password"
    };

    private static string? FindTests()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "tests", "StrengthPlanner.Tests");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        return null;
    }

    private static IEnumerable<(string File, string Text)> Sources()
    {
        var root = FindTests();
        if (root is null)
        {
            yield break;
        }

        foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(root, file);
            var separator = Path.DirectorySeparatorChar;
            if (relative.StartsWith($"obj{separator}") || relative.StartsWith($"bin{separator}")
                || relative.Contains($"{separator}obj{separator}") || relative.Contains($"{separator}bin{separator}")
                || Path.GetFileName(file) == nameof(NoRealMailInTestsTests) + ".cs")
            {
                continue;
            }

            yield return (relative, File.ReadAllText(file));
        }
    }

    private static bool IsThisMachineOrMadeUp(string host) =>
        host.Length == 0
        || host is "127.0.0.1" or "localhost" or "::1"
        || host == "example.test"
        || host.EndsWith(".example.test", StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void ThereAreSourcesToRead()
    {
        // Without this the other two would pass on an empty list, which is the failure they exist to prevent.
        Assert.NotNull(FindTests());
        Assert.NotEmpty(Sources());
    }

    [Fact]
    public void EveryHostATestNames_IsThisMachineOrMadeUp()
    {
        var real = Sources()
            .SelectMany(source => HostAssignment.Matches(source.Text)
                .Select(match => (source.File, Host: match.Groups["host"].Value)))
            .Where(found => !IsThisMachineOrMadeUp(found.Host))
            .Select(found => $"{found.File}: {found.Host}")
            .ToList();

        Assert.True(
            real.Count == 0,
            "A test names a host that may be a real mail service, and every message it sent would count against the "
            + $"daily limit: {string.Join("; ", real)}. Use 127.0.0.1 with FakeSmtpServer, or a name ending in "
            + ".example.test with RecordingMailSender.");
    }

    [Fact]
    public void NoTestNamesAMailService_OrReadsTheSettingsOfTheRealOne()
    {
        var found = Sources()
            .SelectMany(source => ForbiddenNames.Concat(ForbiddenSettingsSources)
                .Where(name => source.Text.Contains(name, StringComparison.OrdinalIgnoreCase))
                .Select(name => $"{source.File}: {name}"))
            .ToList();

        Assert.True(
            found.Count == 0,
            "A test mentions a real mail service or reads where its settings are kept: "
            + $"{string.Join("; ", found)}. Tests must not be able to send a real message.");
    }
}
