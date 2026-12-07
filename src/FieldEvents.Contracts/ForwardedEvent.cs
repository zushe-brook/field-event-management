namespace FieldEvents.Contracts;

/// <summary>
/// An event as the Agent forwards it to the server. Shared by both, so a change to the
/// contract fails to compile on the side that was not updated.
/// </summary>
public sealed record ForwardedEvent(
    Guid IdempotencyKey,
    string SourceId,
    string SourceType,
    string SourceEventId,
    string Title,
    string? Description,
    string Priority,
    DateTimeOffset OccurredAt,
    DateTimeOffset ReceivedAt,
    decimal? Latitude,
    decimal? Longitude,
    string? LocationText);
