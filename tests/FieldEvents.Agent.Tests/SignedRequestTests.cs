using FieldEvents.Contracts.Signing;

namespace FieldEvents.Agent.Tests;

public class SignedRequestTests
{
    private const string Secret = "test-secret-of-sufficient-length-123";
    private const string Body = """{"title":"Pump pressure low"}""";
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
    private static readonly long Timestamp = Now.ToUnixTimeSeconds();

    [Fact]
    public void A_correctly_signed_request_is_valid()
    {
        var signature = SignedRequest.Sign(Secret, Timestamp, Body);

        Assert.Equal(SignatureCheck.Valid, SignedRequest.Verify(Secret, Timestamp.ToString(), signature, Body, Now));
    }

    [Fact]
    public void A_changed_body_is_rejected()
    {
        var signature = SignedRequest.Sign(Secret, Timestamp, Body);

        Assert.Equal(SignatureCheck.BadSignature, SignedRequest.Verify(Secret, Timestamp.ToString(), signature, Body.Replace("low", "high"), Now));
    }

    [Fact]
    public void A_signature_made_with_another_secret_is_rejected()
    {
        var signature = SignedRequest.Sign("another-secret-of-sufficient-length", Timestamp, Body);

        Assert.Equal(SignatureCheck.BadSignature, SignedRequest.Verify(Secret, Timestamp.ToString(), signature, Body, Now));
    }

    [Fact]
    public void A_changed_timestamp_breaks_the_signature()
    {
        var signature = SignedRequest.Sign(Secret, Timestamp, Body);

        Assert.Equal(SignatureCheck.BadSignature, SignedRequest.Verify(Secret, (Timestamp - 60).ToString(), signature, Body, Now));
    }

    [Theory]
    [InlineData(-301)]
    [InlineData(301)]
    public void A_timestamp_more_than_five_minutes_away_is_rejected_as_a_possible_replay(int offsetSeconds)
    {
        var old = Timestamp + offsetSeconds;
        var signature = SignedRequest.Sign(Secret, old, Body);

        Assert.Equal(SignatureCheck.StaleTimestamp, SignedRequest.Verify(Secret, old.ToString(), signature, Body, Now));
    }

    [Theory]
    [InlineData(null, "abc")]
    [InlineData("1765101600", null)]
    [InlineData("not-a-number", "abc")]
    public void Missing_or_malformed_headers_are_rejected(string? timestamp, string? signature)
    {
        Assert.Equal(SignatureCheck.Malformed, SignedRequest.Verify(Secret, timestamp, signature, Body, Now));
    }
}
