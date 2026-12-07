namespace FieldEvents.Domain.Events;

/// <summary>The user performing an action, with the role taken from their token.</summary>
public sealed record Actor(Guid UserId, Role Role);

/// <summary>The external source that reported the event, as identified by the Agent.</summary>
public sealed record EventSource(string Id, string Type);

public sealed record Location(decimal? Latitude, decimal? Longitude, string? Description);
