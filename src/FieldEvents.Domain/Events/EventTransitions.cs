namespace FieldEvents.Domain.Events;

/// <summary>
/// The single definition of which status changes are allowed, and by which role.
/// Anything not listed here is rejected. See docs/architecture.md, section 5.2.
/// </summary>
public static class EventTransitions
{
    private static readonly IReadOnlyDictionary<(EventStatus From, EventStatus To), Role[]> Allowed = Build();

    private static Dictionary<(EventStatus, EventStatus), Role[]> Build()
    {
        Role[] dispatcher = [Role.Dispatcher];
        Role[] technician = [Role.Technician];
        Role[] both = [Role.Dispatcher, Role.Technician];

        var table = new Dictionary<(EventStatus, EventStatus), Role[]>
        {
            [(EventStatus.New, EventStatus.Assigned)] = dispatcher,
            [(EventStatus.Assigned, EventStatus.New)] = dispatcher,
            [(EventStatus.Assigned, EventStatus.Acknowledged)] = technician,
            [(EventStatus.Acknowledged, EventStatus.InProgress)] = technician,
            [(EventStatus.InProgress, EventStatus.WaitingForInfo)] = technician,
            [(EventStatus.WaitingForInfo, EventStatus.InProgress)] = technician,
            [(EventStatus.InProgress, EventStatus.Paused)] = both,
            [(EventStatus.Paused, EventStatus.InProgress)] = technician,
            [(EventStatus.InProgress, EventStatus.Resolved)] = technician,
            [(EventStatus.Resolved, EventStatus.InProgress)] = dispatcher,
        };

        // Transfer to another technician from every state where a technician holds the event.
        foreach (var from in new[] { EventStatus.Assigned, EventStatus.Acknowledged, EventStatus.InProgress, EventStatus.WaitingForInfo, EventStatus.Paused })
        {
            table[(from, EventStatus.Assigned)] = dispatcher;
        }

        // The dispatcher may close or cancel from any active state.
        foreach (var from in Enum.GetValues<EventStatus>().Where(s => !IsFinal(s)))
        {
            table[(from, EventStatus.Closed)] = dispatcher;
            table[(from, EventStatus.Cancelled)] = dispatcher;
        }

        return table;
    }

    public static bool IsFinal(EventStatus status) => status is EventStatus.Closed or EventStatus.Cancelled;

    public static bool IsAllowed(EventStatus from, EventStatus to, Role role) =>
        Allowed.TryGetValue((from, to), out var roles) && roles.Contains(role);

    /// <summary>The statuses this role may move an event to from <paramref name="from"/>; used by the UI to show only valid actions.</summary>
    public static IReadOnlyCollection<EventStatus> AllowedTargets(EventStatus from, Role role) =>
        Allowed.Where(t => t.Key.From == from && t.Value.Contains(role)).Select(t => t.Key.To).ToArray();
}
