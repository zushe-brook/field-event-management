using System.Text.Json;
using FieldEvents.Agent.Outbox;
using FieldEvents.Contracts;
using FieldEvents.Contracts.Signing;

namespace FieldEvents.Agent.Ingress;

/// <summary>POST /events: authenticate, validate, store in the outbox, then acknowledge with 202.</summary>
public static class IngressEndpoint
{
    public static async Task<IResult> ReceiveAsync(HttpRequest http, ISourceAdapter adapter, IOutbox outbox, TimeProvider clock)
    {
        using var reader = new StreamReader(http.Body);
        var body = await reader.ReadToEndAsync();

        var auth = adapter.Authenticate(new IngressRequest(
            http.Headers[SignatureHeaders.SourceId], http.Headers[SignatureHeaders.Timestamp], http.Headers[SignatureHeaders.Signature], body));
        if (!auth.Succeeded) return Results.Unauthorized();

        var map = adapter.Map(body);
        if (!map.Succeeded) return Results.ValidationProblem(map.Errors);

        var source = auth.Source!;
        var e = map.Event!;
        var receivedAt = clock.GetUtcNow();
        var idempotencyKey = Guid.CreateVersion7(receivedAt);

        var forwarded = new ForwardedEvent(
            idempotencyKey, source.Id, source.Type, e.EventId!, e.Title!, e.Description, e.Priority!,
            e.OccurredAt!.Value, receivedAt, e.Location?.Latitude, e.Location?.Longitude, e.Location?.Description);

        // A resend of an event already stored is acknowledged the same way, without a second copy.
        await outbox.TryAddAsync(new OutboxMessage(
            idempotencyKey, source.Id, e.EventId!, JsonSerializer.Serialize(forwarded, JsonSerializerOptions.Web), receivedAt));

        return Results.Accepted();
    }
}
