namespace FieldEvents.Agent.Outbox;

/// <summary>An event waiting in the Agent's local outbox. <see cref="Id"/> is the idempotency key sent to the server.</summary>
public sealed record OutboxMessage(
    Guid Id,
    string SourceId,
    string SourceEventId,
    string Payload,
    DateTimeOffset ReceivedAt,
    int Attempts = 0);

public interface IOutbox
{
    /// <summary>Stores the message; returns false if this source already sent this event.</summary>
    Task<bool> TryAddAsync(OutboxMessage message);

    /// <summary>Pending messages in order of arrival, stopping at the first one whose retry time has not come yet.</summary>
    Task<IReadOnlyList<OutboxMessage>> GetDueAsync(DateTimeOffset now, int max);

    Task MarkSentAsync(Guid id);
    Task ScheduleRetryAsync(Guid id, int attempts, DateTimeOffset nextAttemptAt, string error);
    Task MarkDeadLetterAsync(Guid id, string error);
}
