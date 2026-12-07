using System.Text.Json.Serialization;

namespace FieldEvents.Domain.Events;

public enum HistoryType
{
    Received,
    StatusChanged,
    Assigned,
    PriorityChanged,
}

/// <summary>Type-specific details of a history entry, stored as JSON. See docs/architecture.md, section 10.9.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(StatusChangeDetails), "status")]
[JsonDerivedType(typeof(AssignmentDetails), "assignment")]
[JsonDerivedType(typeof(PriorityChangeDetails), "priority")]
public abstract record HistoryDetails;

public sealed record StatusChangeDetails(EventStatus From, EventStatus To) : HistoryDetails;

public sealed record AssignmentDetails(Guid? FromTechnicianId, Guid? ToTechnicianId) : HistoryDetails;

public sealed record PriorityChangeDetails(Priority From, Priority To) : HistoryDetails;

/// <summary>One change in an event's life. <see cref="ChangedByUserId"/> is null for changes made by the system.</summary>
public sealed record EventHistoryEntry(
    HistoryType Type,
    EventStatus ToStatus,
    HistoryDetails? Details,
    Guid? ChangedByUserId,
    DateTimeOffset ChangedAt,
    string? Note);
