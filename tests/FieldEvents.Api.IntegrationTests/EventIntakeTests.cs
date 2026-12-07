using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FieldEvents.Contracts;
using FieldEvents.Contracts.Signing;

namespace FieldEvents.Api.IntegrationTests;

/// <summary>The Agent forwards an event; the server saves it once and lists it for dispatchers.</summary>
[Collection(nameof(ApiCollection))]
public sealed class EventIntakeTests(ApiFactory api)
{
    public static ForwardedEvent NewForwarded(string title = "Pump pressure low") => new(
        Guid.CreateVersion7(), "sensor-12", "Sensor", $"evt-{Guid.NewGuid():N}", title, "Pressure under threshold",
        "High", DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow, 31.7683m, 35.2137m, "Station 4");

    public static HttpRequestMessage SignedPost(ForwardedEvent e, string secret = ApiFactory.AgentSecret)
    {
        var body = JsonSerializer.Serialize(e, JsonSerializerOptions.Web);
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/events") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        request.Headers.Add(SignatureHeaders.AgentId, ApiFactory.AgentId);
        request.Headers.Add(SignatureHeaders.Timestamp, ts.ToString());
        request.Headers.Add(SignatureHeaders.Signature, SignedRequest.Sign(secret, ts, body));
        return request;
    }

    private async Task<List<JsonElement>> ActiveEventsAsync()
    {
        var dispatcher = await api.ClientForAsync("dispatcher", ApiFactory.DispatcherPassword);
        return (await dispatcher.GetFromJsonAsync<List<JsonElement>>("/api/events"))!;
    }

    [Fact]
    public async Task A_signed_event_from_the_Agent_is_saved_and_listed_for_dispatchers()
    {
        var forwarded = NewForwarded("Saved and listed");

        var response = await api.CreateClient().SendAsync(SignedPost(forwarded));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var listed = Assert.Single(await ActiveEventsAsync(), e => e.GetProperty("title").GetString() == "Saved and listed");
        Assert.Equal("New", listed.GetProperty("status").GetString());
        Assert.Equal("High", listed.GetProperty("priority").GetString());
    }

    [Fact]
    public async Task The_same_event_forwarded_twice_is_saved_once()
    {
        var forwarded = NewForwarded("Forwarded twice");

        var first = await api.CreateClient().SendAsync(SignedPost(forwarded));
        var second = await api.CreateClient().SendAsync(SignedPost(forwarded));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Single(await ActiveEventsAsync(), e => e.GetProperty("title").GetString() == "Forwarded twice");
    }

    [Fact]
    public async Task A_request_not_signed_by_a_known_Agent_is_rejected()
    {
        var response = await api.CreateClient().SendAsync(SignedPost(NewForwarded(), secret: "a-wrong-secret-of-sufficient-length"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
