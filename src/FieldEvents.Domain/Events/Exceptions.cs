namespace FieldEvents.Domain.Events;

public abstract class DomainException(string message) : Exception(message);

/// <summary>The requested status change is not in the transition table for this role.</summary>
public sealed class InvalidTransitionException(EventStatus from, EventStatus to, Role role)
    : DomainException($"A {role} cannot move an event from {from} to {to}.")
{
    public EventStatus From { get; } = from;
    public EventStatus To { get; } = to;
    public Role Role { get; } = role;
}

/// <summary>A technician tried to act on an event that is not assigned to them.</summary>
public sealed class NotAssignedTechnicianException(Guid eventId, Guid technicianId)
    : DomainException($"Event {eventId} is not assigned to technician {technicianId}.");

/// <summary>The actor's role may not perform this action at all.</summary>
public sealed class UnauthorizedActionException(string action, Role role)
    : DomainException($"A {role} may not {action}.");
