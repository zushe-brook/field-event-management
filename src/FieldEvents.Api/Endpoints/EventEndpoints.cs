using System.Text.Json;
using FieldEvents.Api.Security;
using FieldEvents.Application.Events;
using FieldEvents.Contracts;

namespace FieldEvents.Api.Endpoints;

public static class EventEndpoints
{
    public static void MapEventEndpoints(this IEndpointRouteBuilder app)
    {
        // The Agent forwards events here. Authenticated by the Agent's signature, not by a user token.
        app.MapPost("/api/events", async (HttpRequest http, AgentSignatureVerifier agents, ReceiveEventHandler handler, CancellationToken ct) =>
        {
            using var reader = new StreamReader(http.Body);
            var body = await reader.ReadToEndAsync(ct);
            if (!agents.IsValid(http, body))
                return Results.Unauthorized();

            ForwardedEvent? forwarded;
            try
            {
                forwarded = JsonSerializer.Deserialize<ForwardedEvent>(body, JsonSerializerOptions.Web);
            }
            catch (JsonException)
            {
                return Results.BadRequest();
            }
            if (forwarded is null) return Results.BadRequest();

            var result = await handler.HandleAsync(forwarded, ct);
            return result.Outcome switch
            {
                ReceiveOutcome.Created => Results.Created($"/api/events/{result.EventId}", new { id = result.EventId }),
                ReceiveOutcome.Duplicate => Results.Ok(),
                _ => Results.BadRequest(result.Error),
            };
        });

        app.MapGet("/api/events", (IEventQueries queries, CancellationToken ct) => queries.GetActiveAsync(ct))
            .RequireAuthorization(Policies.Dispatcher);

        app.MapGet("/api/events/{id:guid}", async (Guid id, IEventQueries queries, CancellationToken ct) =>
                await queries.GetDetailsAsync(id, ct) is { } details ? Results.Ok(details) : Results.NotFound())
            .RequireAuthorization(Policies.Dispatcher);
    }
}
