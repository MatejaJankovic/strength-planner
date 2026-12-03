using System.Buffers.Binary;
using System.Formats.Cbor;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace StrengthPlanner.Tests.Testing;

/// <summary>
/// A device holding one passkey, written to the WebAuthn format: it answers the server's challenges the way a
/// browser would, so the real Identity handler checks real signatures. Each part of an answer can be made wrong.
/// It stands in for the protocol, not for a browser or a phone.
/// </summary>
internal sealed class SoftAuthenticator : IDisposable
{
    public const byte UserPresent = 0x01;
    public const byte UserVerified = 0x04;
    public const byte BackupEligible = 0x08;
    public const byte BackedUp = 0x10;
    private const byte AttestedCredential = 0x40;

    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public byte[] CredentialId { get; } = RandomNumberGenerator.GetBytes(32);

    public string? UserHandle { get; set; }

    public uint Counter { get; set; }

    /// <summary>What an answer says, where a test wants it to say something else.</summary>
    public sealed record Answer
    {
        public required string Origin { get; init; }
        public bool CrossOrigin { get; init; }
        public string? RpId { get; init; }
        public byte Flags { get; init; } = UserPresent | UserVerified;
        public string? Challenge { get; init; }
        public ECDsa? SigningKey { get; init; }
        public string? Type { get; init; }
    }

    /// <summary>The credential a browser returns after creating a passkey for these options.</summary>
    public string Create(string optionsJson, Answer answer)
    {
        using var options = JsonDocument.Parse(optionsJson);
        var root = options.RootElement;
        var rpId = answer.RpId ?? root.GetProperty("rp").GetProperty("id").GetString()!;
        UserHandle = root.GetProperty("user").GetProperty("id").GetString();

        var clientData = ClientData(answer.Type ?? "webauthn.create", answer.Challenge ?? root.GetProperty("challenge").GetString()!, answer);

        var publicKey = _key.ExportParameters(includePrivateParameters: false);
        var cose = new CborWriter(CborConformanceMode.Ctap2Canonical);
        cose.WriteStartMap(5);
        cose.WriteInt32(1);
        cose.WriteInt32(2);
        cose.WriteInt32(3);
        cose.WriteInt32(-7);
        cose.WriteInt32(-1);
        cose.WriteInt32(1);
        cose.WriteInt32(-2);
        cose.WriteByteString(publicKey.Q.X!);
        cose.WriteInt32(-3);
        cose.WriteByteString(publicKey.Q.Y!);
        cose.WriteEndMap();

        var length = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(length, (ushort)CredentialId.Length);
        byte[] authenticatorData =
        [
            .. Header(rpId, (byte)(answer.Flags | AttestedCredential)),
            .. new byte[16],
            .. length,
            .. CredentialId,
            .. cose.Encode()
        ];

        var attestation = new CborWriter(CborConformanceMode.Ctap2Canonical);
        attestation.WriteStartMap(3);
        attestation.WriteTextString("fmt");
        attestation.WriteTextString("none");
        attestation.WriteTextString("attStmt");
        attestation.WriteStartMap(0);
        attestation.WriteEndMap();
        attestation.WriteTextString("authData");
        attestation.WriteByteString(authenticatorData);
        attestation.WriteEndMap();

        return Credential(new Dictionary<string, object?>
        {
            ["clientDataJSON"] = Encode(clientData),
            ["attestationObject"] = Encode(attestation.Encode()),
            ["transports"] = new[] { "internal" }
        });
    }

    /// <summary>The credential a browser returns after signing in with this passkey.</summary>
    public string SignIn(string optionsJson, Answer answer)
    {
        using var options = JsonDocument.Parse(optionsJson);
        var root = options.RootElement;
        var rpId = answer.RpId ?? root.GetProperty("rpId").GetString()!;
        var clientData = ClientData(answer.Type ?? "webauthn.get", answer.Challenge ?? root.GetProperty("challenge").GetString()!, answer);
        var authenticatorData = Header(rpId, answer.Flags);

        byte[] signed = [.. authenticatorData, .. SHA256.HashData(clientData)];
        var signature = (answer.SigningKey ?? _key).SignData(signed, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);

        return Credential(new Dictionary<string, object?>
        {
            ["clientDataJSON"] = Encode(clientData),
            ["authenticatorData"] = Encode(authenticatorData),
            ["signature"] = Encode(signature),
            ["userHandle"] = UserHandle
        });
    }

    public void Dispose() => _key.Dispose();

    private byte[] Header(string rpId, byte flags)
    {
        var counter = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(counter, Counter);
        return [.. SHA256.HashData(Encoding.UTF8.GetBytes(rpId)), flags, .. counter];
    }

    private static byte[] ClientData(string type, string challenge, Answer answer) =>
        JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["type"] = type,
            ["challenge"] = challenge,
            ["origin"] = answer.Origin,
            ["crossOrigin"] = answer.CrossOrigin
        });

    private string Credential(Dictionary<string, object?> response) =>
        JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["id"] = Encode(CredentialId),
            ["rawId"] = Encode(CredentialId),
            ["type"] = "public-key",
            ["clientExtensionResults"] = new Dictionary<string, object>(),
            ["response"] = response
        });

    private static string Encode(byte[] bytes) => WebEncoders.Base64UrlEncode(bytes);
}
