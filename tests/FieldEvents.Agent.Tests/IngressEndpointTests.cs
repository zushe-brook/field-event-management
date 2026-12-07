using System.Net;
using System.Text;
using System.Text.Json;
using FieldEvents.Agent.Ingress;
using FieldEvents.Agent.Outbox;
using FieldEvents.Contracts;
using FieldEvents.Contracts.Signing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;

namespace FieldEvents.Agent.Tests;

/// <summary>The Agent's HTTPS entry point for sources: authenticate, validate, store, acknowledge.</summary>
public sealed class IngressEndpointTests : IAsyncLifetime
{
    private static readonly SourceDefinition Sensor = new() { Id = "sensor-12", Type = "Sensor", Secret = "sensor-secret-of-sufficient-length" };
    private readonly string _outboxPath = Path.Combine(Path.GetTempPath(), $"outbox-{Guid.NewGuid():N}.db");
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero));
    private WebApplicationFactory<Program> _factory = null!;
    private SqliteOutbox _outbox = null!;

    public async Task InitializeAsync()
    {
        _outbox = new SqliteOutbox($"Data Source={_outboxPath}");
        await _outbox.InitializeAsync();
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(web =>
        {
            web.UseEnvironment("Testing");
            web.ConfigureTestServices(services =>
            {
                services.AddSingleton<ISourceRegistry>(new StaticSourceRegistry([Sensor]));
                services.AddSingleton<IOutbox>(_outbox);
                services.AddSingleton<TimeProvider>(_clock);
                services.RemoveAll<IHostedService>(); // no forwarding in these tests
            });
        });
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_outboxPath);
    }

    private const string ValidBody = """
        {
          "eventId": "evt-1001",
          "title": "Pump pressure low",
          "description": "Pressure under threshold at station 4",
          "priority": "High",
          "occurredAt": "2026-12-07T09:59:00Z",
          "location": { "latitude": 31.7683, "longitude": 35.2137, "description": "Station 4" }
        }
        """;

    private async Task<HttpResponseMessage> Send(string body, string sourceId = "sensor-12", string? secret = null)
    {
        var ts = _clock.GetUtcNow().ToUnixTimeSeconds();
        var request = new HttpRequestMessage(HttpMethod.Post, "/events") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        request.Headers.Add(SignatureHeaders.SourceId, sourceId);
        request.Headers.Add(SignatureHeaders.Timestamp, ts.ToString());
        request.Headers.Add(SignatureHeaders.Signature, SignedRequest.Sign(secret ?? Sensor.Secret, ts, body));
        return await _factory.CreateClient().SendAsync(request);
    }

    [Fact]
    public async Task A_valid_signed_event_is_stored_and_acknowledged()
    {
        var response = await Send(ValidBody);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var stored = Assert.Single(await _outbox.GetDueAsync(_clock.GetUtcNow(), 10));
        Assert.Equal("evt-1001", stored.SourceEventId);

        var forwarded = JsonSerializer.Deserialize<ForwardedEvent>(stored.Payload, JsonSerializerOptions.Web)!;
        Assert.Equal(stored.Id, forwarded.IdempotencyKey);
        Assert.Equal("sensor-12", forwarded.SourceId);
        Assert.Equal("Sensor", forwarded.SourceType);
        Assert.Equal("Pump pressure low", forwarded.Title);
        Assert.Equal("High", forwarded.Priority);
        Assert.Equal(31.7683m, forwarded.Latitude);
        Assert.Equal(_clock.GetUtcNow(), forwarded.ReceivedAt);
    }

    [Fact]
    public async Task A_resent_event_is_acknowledged_but_stored_once()
    {
        await Send(ValidBody);
        var second = await Send(ValidBody);

        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
        Assert.Single(await _outbox.GetDueAsync(_clock.GetUtcNow(), 10));
    }

    [Fact]
    public async Task An_unknown_source_is_rejected_and_nothing_is_stored()
    {
        var response = await Send(ValidBody, sourceId: "intruder");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(await _outbox.GetDueAsync(_clock.GetUtcNow(), 10));
    }

    [Fact]
    public async Task A_bad_signature_is_rejected_and_nothing_is_stored()
    {
        var response = await Send(ValidBody, secret: "a-wrong-secret-of-sufficient-length");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(await _outbox.GetDueAsync(_clock.GetUtcNow(), 10));
    }

    [Theory]
    [InlineData("""{ "eventId": "e", "occurredAt": "2026-12-07T09:59:00Z" }""")]
    [InlineData("""{ "title": "No id", "occurredAt": "2026-12-07T09:59:00Z" }""")]
    [InlineData("""{ "eventId": "e", "title": "Bad priority", "priority": "Urgentish", "occurredAt": "2026-12-07T09:59:00Z" }""")]
    [InlineData("not json")]
    public async Task An_invalid_event_is_rejected_with_400(string body)
    {
        var response = await Send(body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await _outbox.GetDueAsync(_clock.GetUtcNow(), 10));
    }
}
