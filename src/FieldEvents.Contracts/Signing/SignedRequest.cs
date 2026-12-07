using System.Security.Cryptography;
using System.Text;

namespace FieldEvents.Contracts.Signing;

public enum SignatureCheck
{
    Valid,
    Malformed,
    StaleTimestamp,
    BadSignature,
}

/// <summary>Header names for signed requests, used by sources toward the Agent and by the Agent toward the server.</summary>
public static class SignatureHeaders
{
    public const string SourceId = "X-Source-Id";
    public const string AgentId = "X-Agent-Id";
    public const string Timestamp = "X-Timestamp";
    public const string Signature = "X-Signature";
}

/// <summary>
/// HMAC-SHA256 request signing: the sender signs "timestamp.body" with a shared secret,
/// and the receiver recomputes the signature and compares in constant time.
/// See docs/architecture.md, section 8.3.
/// </summary>
public static class SignedRequest
{
    public static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(5);

    public static string Sign(string secret, long unixTimestamp, string body)
    {
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{unixTimestamp}.{body}"));
        return Convert.ToHexStringLower(mac);
    }

    public static SignatureCheck Verify(string secret, string? timestampHeader, string? signatureHeader, string body, DateTimeOffset now)
    {
        if (signatureHeader is null || !long.TryParse(timestampHeader, out var timestamp))
            return SignatureCheck.Malformed;

        var age = now - DateTimeOffset.FromUnixTimeSeconds(timestamp);
        if (age.Duration() > Tolerance)
            return SignatureCheck.StaleTimestamp;

        var expected = Convert.FromHexString(Sign(secret, timestamp, body));
        byte[] actual;
        try
        {
            actual = Convert.FromHexString(signatureHeader);
        }
        catch (FormatException)
        {
            return SignatureCheck.BadSignature;
        }

        return CryptographicOperations.FixedTimeEquals(expected, actual) ? SignatureCheck.Valid : SignatureCheck.BadSignature;
    }
}
