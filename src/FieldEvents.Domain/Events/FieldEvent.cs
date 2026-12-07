namespace FieldEvents.Domain.Events;

/// <summary>
/// A field event and its lifecycle. Every change goes through a method that checks
/// the transition table and records a history entry.
/// </summary>
public sealed class FieldEvent
{
    private readonly List<EventHistoryEntry> _history = [];

    private FieldEvent()
    {
        // For EF Core.
        Source = null!;
        Title = null!;
        Location = null!;
    }

    public Guid Id { get; private set; }
    public Guid IdempotencyKey { get; private set; }
    public EventSource Source { get; private set; }
    public string Title { get; private set; }
    public string? Description { get; private set; }
    public Location Location { get; private set; }
    public Priority Priority { get; private set; }
    public EventStatus Status { get; private set; }
    public Guid? AssignedTechnicianId { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset ReceivedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<EventHistoryEntry> History => _history;

    public static FieldEvent Receive(
        Guid id,
        Guid idempotencyKey,
        EventSource source,
        string title,
        string? description,
        Location location,
        Priority priority,
        DateTimeOffset occurredAt,
        DateTimeOffset receivedAt,
        TimeProvider clock)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        var now = clock.GetUtcNow();

        var e = new FieldEvent
        {
            Id = id,
            IdempotencyKey = idempotencyKey,
            Source = source,
            Title = title,
            Description = description,
            Location = location,
            Priority = priority,
            Status = EventStatus.New,
            OccurredAt = occurredAt,
            ReceivedAt = receivedAt,
            CreatedAt = now,
            UpdatedAt = now,
        };
        e._history.Add(new EventHistoryEntry(HistoryType.Received, EventStatus.New, null, null, now, null));
        return e;
    }

    /// <summary>Assigns a new event, or transfers an active one to another technician.</summary>
    public void Assign(Guid technicianId, Actor actor, TimeProvider clock, string? note = null)
    {
        EnsureAllowed(EventStatus.Assigned, actor);
        if (technicianId == AssignedTechnicianId)
            throw new InvalidOperationException("The event is already assigned to this technician.");

        var details = new AssignmentDetails(AssignedTechnicianId, technicianId);
        AssignedTechnicianId = technicianId;
        Apply(EventStatus.Assigned, HistoryType.Assigned, details, actor, clock, note);
    }

    /// <summary>Returns an assigned event to the queue, without a technician.</summary>
    public void Unassign(Actor actor, TimeProvider clock, string? note = null)
    {
        EnsureAllowed(EventStatus.New, actor);

        var details = new AssignmentDetails(AssignedTechnicianId, null);
        AssignedTechnicianId = null;
        Apply(EventStatus.New, HistoryType.Unassigned, details, actor, clock, note);
    }

    public void ChangeStatus(EventStatus to, Actor actor, TimeProvider clock, string? note = null)
    {
        if (to is EventStatus.Assigned or EventStatus.New)
            throw new InvalidOperationException($"Use {(to == EventStatus.Assigned ? nameof(Assign) : nameof(Unassign))} to move an event to {to}.");

        EnsureAllowed(to, actor);
        if (actor.Role == Role.Technician && actor.UserId != AssignedTechnicianId)
            throw new NotAssignedTechnicianException(Id, actor.UserId);

        Apply(to, HistoryType.StatusChanged, new StatusChangeDetails(Status, to), actor, clock, note);
    }

    public void ChangePriority(Priority priority, Actor actor, TimeProvider clock)
    {
        if (actor.Role != Role.Dispatcher)
            throw new UnauthorizedActionException("change an event's priority", actor.Role);
        if (EventTransitions.IsFinal(Status))
            throw new InvalidOperationException($"A {Status} event cannot change.");

        var details = new PriorityChangeDetails(Priority, priority);
        Priority = priority;
        Record(HistoryType.PriorityChanged, details, actor, clock, null);
    }

    private void EnsureAllowed(EventStatus to, Actor actor)
    {
        if (!EventTransitions.IsAllowed(Status, to, actor.Role))
            throw new InvalidTransitionException(Status, to, actor.Role);
    }

    private void Apply(EventStatus to, HistoryType type, HistoryDetails details, Actor actor, TimeProvider clock, string? note)
    {
        Status = to;
        Record(type, details, actor, clock, note);
    }

    private void Record(HistoryType type, HistoryDetails details, Actor actor, TimeProvider clock, string? note)
    {
        var now = clock.GetUtcNow();
        UpdatedAt = now;
        _history.Add(new EventHistoryEntry(type, Status, details, actor.UserId, now, note));
    }
}
