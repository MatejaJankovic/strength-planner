using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace StrengthPlanner.Tests.Testing;

/// <summary>
/// A mail server on this machine for one connection: it offers STARTTLS with a certificate of its own,
/// accepts one message and keeps what it received.
/// </summary>
internal sealed class FakeSmtpServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    /// <summary>
    /// One certificate for the whole run. Making a 2048-bit key for every server cost CPU while the tests of
    /// all classes ran side by side, which is when a few of them stalled on a slow runner.
    /// </summary>
    private static readonly Lazy<X509Certificate2> SharedCertificate = new(NewCertificate);

    public FakeSmtpServer()
    {
        // The first server of the run pays for the key here, before the listener exists, and not later while a
        // client is already waiting for the answer to STARTTLS.
        _ = SharedCertificate.Value;
        _listener.Start();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>Close the connection instead of answering QUIT.</summary>
    public bool HangUpOnQuit { get; init; }

    /// <summary>The command it stops answering at, keeping the connection open.</summary>
    public string? SilentOn { get; init; }

    /// <summary>The answer to the sender's address; accepted unless a test says otherwise.</summary>
    public string MailFromReply { get; init; } = "250 ok";

    /// <summary>Commands received after the connection was encrypted.</summary>
    public List<string> EncryptedCommands { get; } = new();

    /// <summary>The message as it went over the wire.</summary>
    public string? Data { get; private set; }

    /// <summary>
    /// What the server saw, in order, with the failure that stopped it. A test that times out waiting for this
    /// server says nothing about which side stopped answering; this does.
    /// </summary>
    public string Describe(Task serving)
    {
        lock (_transcript)
            return $"server task {serving.Status}{(serving.Exception is { } failure ? $" ({failure.GetBaseException().Message})" : "")}; "
                + $"saw [{string.Join(" | ", _transcript)}]";
    }

    private readonly List<string> _transcript = new();

    private void Note(string text)
    {
        lock (_transcript)
            _transcript.Add(text);
    }

    public async Task ServeAsync()
    {
        try
        {
            await ServeCoreAsync();
        }
        catch (Exception exception)
        {
            Note($"failed: {exception.GetType().Name}: {exception.Message}");
            throw;
        }
    }

    private async Task ServeCoreAsync()
    {
        using var client = await _listener.AcceptTcpClientAsync();
        Note("accepted");
        Stream stream = client.GetStream();
        var encrypted = false;
        await WriteAsync(stream, "220 localhost ESMTP");
        Note("greeted");

        while (await ReadLineAsync(stream) is { } line)
        {
            Note(encrypted ? $"tls:{line.Split(' ')[0]}" : line.Split(' ')[0]);
            if (encrypted)
                EncryptedCommands.Add(line);

            var command = line.Split(' ')[0].ToUpperInvariant();
            if (command == SilentOn)
            {
                // Klijent koji je odustao ume da prekine vezu umesto da je zatvori, pa čitanje baca izuzetak. Baš to se
                // ovde i čeka: test je zbog toga jednom pao pod opterećenjem.
                try
                {
                    while (await ReadLineAsync(stream) is not null)
                    {
                    }
                }
                catch (IOException exception)
                {
                    Note($"client aborted: {exception.Message}");
                }

                return;
            }

            switch (command)
            {
                case "EHLO":
                    await WriteAsync(stream, encrypted
                        ? "250-localhost\r\n250 AUTH PLAIN"
                        : "250-localhost\r\n250 STARTTLS");
                    break;
                case "STARTTLS":
                    await WriteAsync(stream, "220 go ahead");
                    var secured = new SslStream(stream);
                    await secured.AuthenticateAsServerAsync(SharedCertificate.Value);
                    stream = secured;
                    encrypted = true;
                    Note("tls established");
                    break;
                case "AUTH":
                    await WriteAsync(stream, "235 accepted");
                    break;
                case "MAIL":
                    await WriteAsync(stream, MailFromReply);
                    break;
                case "DATA":
                    await WriteAsync(stream, "354 send it");
                    var message = new StringBuilder();
                    while (await ReadLineAsync(stream) is { } part && part != ".")
                    {
                        // Red koji počinje tačkom šalje se sa udvojenom tačkom.
                        message.Append(part.StartsWith("..", StringComparison.Ordinal) ? part[1..] : part)
                            .Append("\r\n");
                    }

                    Data = message.ToString();
                    Note($"data {message.Length} chars");
                    await WriteAsync(stream, "250 queued");
                    break;
                case "QUIT":
                    if (!HangUpOnQuit)
                        await WriteAsync(stream, "221 bye");
                    return;
                default:
                    await WriteAsync(stream, "250 ok");
                    break;
            }
        }

        Note("client closed");
    }

    public void Dispose()
    {
        _listener.Stop();
    }

    private static Task WriteAsync(Stream stream, string reply) =>
        stream.WriteAsync(Encoding.ASCII.GetBytes(reply + "\r\n")).AsTask();

    // Bajt po bajt, da se posle STARTTLS ništa ne bi zateklo u nečijem baferu.
    private static async Task<string?> ReadLineAsync(Stream stream)
    {
        var line = new List<byte>();
        var next = new byte[1];
        while (await stream.ReadAsync(next) == 1)
        {
            if (next[0] == '\n')
                return Encoding.ASCII.GetString(line.ToArray()).TrimEnd('\r');

            line.Add(next[0]);
        }

        return null;
    }

    private static X509Certificate2 NewCertificate()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var created = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

        // Windows ne prihvata privremeni ključ za serversku stranu TLS-a, pa se sertifikat učitava iz PFX-a.
        return X509CertificateLoader.LoadPkcs12(created.Export(X509ContentType.Pfx), password: null);
    }
}
