using System.Security.Cryptography.X509Certificates;

namespace StrengthPlanner.Tests.Testing;

/// <summary>
/// One run of a send against a <see cref="FakeSmtpServer"/>, with the server that answered it kept for the test to
/// inspect and dispose.
/// </summary>
internal sealed class SmtpRun : IDisposable
{
    public SmtpRun(FakeSmtpServer server, Task serving, Exception? failure, IReadOnlyList<string> earlierAttempts)
    {
        Server = server;
        Serving = serving;
        Failure = failure;
        EarlierAttempts = earlierAttempts;
    }

    public FakeSmtpServer Server { get; }

    /// <summary>The server's task, to wait on once the send has finished.</summary>
    public Task Serving { get; }

    /// <summary>What the send threw, other than a timeout; null when it went through.</summary>
    public Exception? Failure { get; }

    /// <summary>The transcripts of the attempts that timed out before this one.</summary>
    public IReadOnlyList<string> EarlierAttempts { get; }

    /// <summary>Throws the failure of the send, with what the server saw, for a test that expects it to go through.</summary>
    public void ThrowIfFailed()
    {
        if (Failure is not null)
        {
            throw new InvalidOperationException($"Sending failed. {Describe()}", Failure);
        }
    }

    public string Describe() =>
        string.Join(" // ", EarlierAttempts.Append($"last attempt: {Server.Describe(Serving)}"));

    public void Dispose() => Server.Dispose();
}

/// <summary>
/// Sends to a fake mail server again, with a fresh one, when the connection stalls.
///
/// On CI a few of these tests timed out without any connection to the message: the server accepted the connection
/// and sent its greeting (transcript <c>accepted | greeted | client closed</c>), and the client did not read it within
/// the limit. That is the connection, and none of these tests is about the connection stalling (the one that is, a
/// server that stops answering, does not use this). Only a timeout is repeated; anything else the send throws is the
/// outcome the test asked about and is returned as it is, and a timeout in every attempt fails with all transcripts.
/// </summary>
internal static class SmtpAttempts
{
    public const int Attempts = 3;

    /// <summary>How long one attempt waits for the server before the next one starts.</summary>
    public static readonly TimeSpan AttemptTimeout = TimeSpan.FromSeconds(10);

    public static async Task<SmtpRun> RunAsync(Func<FakeSmtpServer> create, Func<FakeSmtpServer, Task> send)
    {
        var earlier = new List<string>();

        for (var attempt = 1; ; attempt++)
        {
            var server = create();
            var serving = server.ServeAsync();

            try
            {
                await send(server);
                return new SmtpRun(server, serving, null, earlier);
            }
            catch (TimeoutException) when (attempt < Attempts)
            {
                earlier.Add($"attempt {attempt} timed out: {server.Describe(serving)}");
                server.Dispose();
            }
            catch (TimeoutException timeout)
            {
                // The last attempt: the transcripts of all of them are the failure.
                earlier.Add($"attempt {attempt} timed out: {server.Describe(serving)}");
                server.Dispose();
                throw new InvalidOperationException(
                    $"Every one of {Attempts} attempts timed out. {string.Join(" // ", earlier)}", timeout);
            }
            catch (Exception failure)
            {
                return new SmtpRun(server, serving, failure, earlier);
            }
        }
    }
}
