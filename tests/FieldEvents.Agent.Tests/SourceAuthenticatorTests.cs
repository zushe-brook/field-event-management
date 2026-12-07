using FieldEvents.Agent.Ingress;
using FieldEvents.Contracts.Signing;
using Microsoft.Extensions.Time.Testing;

namespace FieldEvents.Agent.Tests;

public class SourceAuthenticatorTests
{
    private static readonly SourceDefinition Sensor = new() { Id = "sensor-12", Type = "Sensor", Secret = "sensor-secret-of-sufficient-length" };
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero));

    private SourceAuthenticator Authenticator() => new(new StaticSourceRegistry([Sensor]), _clock);

    private string Ts => _clock.GetUtcNow().ToUnixTimeSeconds().ToString();

    [Fact]
    public void A_known_source_with_a_valid_signature_is_authenticated()
    {
        const string body = "{}";
        var signature = SignedRequest.Sign(Sensor.Secret, long.Parse(Ts), body);

        var result = Authenticator().Authenticate("sensor-12", Ts, signature, body);

        Assert.True(result.Succeeded);
        Assert.Equal(Sensor, result.Source);
    }

    [Fact]
    public void An_unknown_source_is_rejected()
    {
        var result = Authenticator().Authenticate("unknown", Ts, "abc", "{}");

        Assert.False(result.Succeeded);
        Assert.Equal("Unknown source.", result.Error);
    }

    [Fact]
    public void A_known_source_with_a_bad_signature_is_rejected()
    {
        var result = Authenticator().Authenticate("sensor-12", Ts, "deadbeef", "{}");

        Assert.False(result.Succeeded);
        Assert.Equal("BadSignature", result.Error);
    }
}
