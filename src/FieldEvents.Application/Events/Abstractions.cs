using FieldEvents.Domain.Events;

namespace FieldEvents.Application.Events;

public interface IEventRepository
{
    /// <summary>Saves a new event; returns false if an event with the same idempotency key already exists.</summary>
    Task<bool> TryAddAsync(FieldEvent fieldEvent, CancellationToken cancellationToken);
}

/// <summary>Real-time notifications to connected users. See docs/architecture.md, section 7.</summary>
public interface IEventNotifier
{
    Task EventCreatedAsync(EventSummary summary, CancellationToken cancellationToken);
}

/// <summary>Reads for the dispatcher's screens.</summary>
public interface IEventQueries
{
    Task<IReadOnlyList<EventSummary>> GetActiveAsync(CancellationToken cancellationToken);

    Task<EventDetails?> GetDetailsAsync(Guid id, CancellationToken cancellationToken);
}

/// <summary>An event with its status history, for the dispatcher's details view.</summary>
public sealed record EventDetails(EventSummary Event, IReadOnlyList<HistoryItem> History)
{
    public static EventDetails From(FieldEvent e) => new(
        EventSummary.From(e),
        e.History.Select(h => new HistoryItem(h.Type.ToString(), h.ToStatus.ToString(), h.ChangedByUserId, h.ChangedAt, h.Note)).ToList());
}

public sealed record HistoryItem(string Type, string ToStatus, Guid? ChangedByUserId, DateTimeOffset ChangedAt, string? Note);

/// <summary>An event as the dispatcher's list shows it.</summary>
public sealed record EventSummary(
    Guid Id,
    string Title,
    string? Description,
    string SourceId,
    string SourceType,
    string Priority,
    string Status,
    string? LocationText,
    DateTimeOffset OccurredAt,
    DateTimeOffset CreatedAt)
{
    public static EventSummary From(FieldEvent e) => new(
        e.Id, e.Title, e.Description, e.Source.Id, e.Source.Type, e.Priority.ToString(), e.Status.ToString(),
        e.Location.Description, e.OccurredAt, e.CreatedAt);
}
