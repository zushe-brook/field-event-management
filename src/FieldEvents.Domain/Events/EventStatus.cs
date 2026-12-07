namespace FieldEvents.Domain.Events;

/// <summary>The lifecycle states of a field event. See docs/architecture.md, section 5.</summary>
public enum EventStatus
{
    New,
    Assigned,
    Acknowledged,
    InProgress,
    WaitingForInfo,
    Paused,
    Resolved,
    Closed,
    Cancelled,
}
