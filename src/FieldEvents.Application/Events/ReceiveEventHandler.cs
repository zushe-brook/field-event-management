using FieldEvents.Contracts;
using FieldEvents.Domain.Events;
using Microsoft.Extensions.Logging;

namespace FieldEvents.Application.Events;

public enum ReceiveOutcome
{
    Created,
    Duplicate,
    Invalid,
}

public sealed record ReceiveResult(ReceiveOutcome Outcome, Guid? EventId = null, string? Error = null);

/// <summary>
/// The server side of the end-to-end flow: save an event forwarded by the Agent, then notify
/// dispatchers. The notification is sent after the save; if it fails, the event stays saved.
/// </summary>
public sealed class ReceiveEventHandler(IEventRepository repository, IEventNotifier notifier, TimeProvider clock, ILogger<ReceiveEventHandler> logger)
{
    public async Task<ReceiveResult> HandleAsync(ForwardedEvent forwarded, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<Priority>(forwarded.Priority, out var priority) || !Enum.IsDefined(priority))
            return new ReceiveResult(ReceiveOutcome.Invalid, Error: $"Unknown priority '{forwarded.Priority}'.");

        var fieldEvent = FieldEvent.Receive(
            id: Guid.CreateVersion7(clock.GetUtcNow()),
            idempotencyKey: forwarded.IdempotencyKey,
            source: new EventSource(forwarded.SourceId, forwarded.SourceType),
            title: forwarded.Title,
            description: forwarded.Description,
            location: new Location(forwarded.Latitude, forwarded.Longitude, forwarded.LocationText),
            priority: priority,
            occurredAt: forwarded.OccurredAt,
            receivedAt: forwarded.ReceivedAt,
            clock: clock);

        if (!await repository.TryAddAsync(fieldEvent, cancellationToken))
            return new ReceiveResult(ReceiveOutcome.Duplicate);

        try
        {
            await notifier.EventCreatedAsync(EventSummary.From(fieldEvent), cancellationToken);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogWarning(e, "Event {EventId} was saved, but dispatchers could not be notified.", fieldEvent.Id);
        }

        return new ReceiveResult(ReceiveOutcome.Created, fieldEvent.Id);
    }
}
