using FieldEvents.Domain.Events;

namespace FieldEvents.Domain.Tests;

/// <summary>
/// The transition table is the specification of the event lifecycle.
/// This test keeps its own copy of the allowed transitions, written from the
/// architecture document, so a change to the production table must be made
/// here as well, on purpose.
/// </summary>
public class EventTransitionsTests
{
    private const Role D = Role.Dispatcher;
    private const Role T = Role.Technician;

    private static readonly EventStatus[] Active =
    [
        EventStatus.New, EventStatus.Assigned, EventStatus.Acknowledged, EventStatus.InProgress,
        EventStatus.WaitingForInfo, EventStatus.Paused, EventStatus.Resolved,
    ];

    private static readonly HashSet<(EventStatus From, EventStatus To, Role Role)> Specification = BuildSpecification();

    private static HashSet<(EventStatus, EventStatus, Role)> BuildSpecification()
    {
        var allowed = new HashSet<(EventStatus, EventStatus, Role)>
        {
            (EventStatus.New, EventStatus.Assigned, D),
            (EventStatus.Assigned, EventStatus.New, D),
            (EventStatus.Assigned, EventStatus.Acknowledged, T),
            (EventStatus.Acknowledged, EventStatus.InProgress, T),
            (EventStatus.InProgress, EventStatus.WaitingForInfo, T),
            (EventStatus.WaitingForInfo, EventStatus.InProgress, T),
            (EventStatus.InProgress, EventStatus.Paused, T),
            (EventStatus.InProgress, EventStatus.Paused, D),
            (EventStatus.Paused, EventStatus.InProgress, T),
            (EventStatus.InProgress, EventStatus.Resolved, T),
            (EventStatus.Resolved, EventStatus.InProgress, D),
        };

        // Transfer to another technician, from every state where a technician holds the event.
        foreach (var from in new[] { EventStatus.Assigned, EventStatus.Acknowledged, EventStatus.InProgress, EventStatus.WaitingForInfo, EventStatus.Paused })
        {
            allowed.Add((from, EventStatus.Assigned, D));
        }

        // The dispatcher may close or cancel from any active state.
        foreach (var from in Active)
        {
            allowed.Add((from, EventStatus.Closed, D));
            allowed.Add((from, EventStatus.Cancelled, D));
        }

        return allowed;
    }

    public static TheoryData<EventStatus, EventStatus, Role> AllowedTransitions()
    {
        var data = new TheoryData<EventStatus, EventStatus, Role>();
        foreach (var (from, to, role) in Specification) data.Add(from, to, role);
        return data;
    }

    public static TheoryData<EventStatus, EventStatus, Role> ForbiddenTransitions()
    {
        var data = new TheoryData<EventStatus, EventStatus, Role>();
        foreach (var from in Enum.GetValues<EventStatus>())
        foreach (var to in Enum.GetValues<EventStatus>())
        foreach (var role in Enum.GetValues<Role>())
        {
            if (!Specification.Contains((from, to, role))) data.Add(from, to, role);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(AllowedTransitions))]
    public void Allowed_transitions_are_permitted_for_their_role(EventStatus from, EventStatus to, Role role)
    {
        Assert.True(EventTransitions.IsAllowed(from, to, role));
    }

    [Theory]
    [MemberData(nameof(ForbiddenTransitions))]
    public void Every_other_transition_is_rejected(EventStatus from, EventStatus to, Role role)
    {
        Assert.False(EventTransitions.IsAllowed(from, to, role));
    }

    [Theory]
    [InlineData(EventStatus.Closed)]
    [InlineData(EventStatus.Cancelled)]
    public void Final_states_have_no_exits(EventStatus final)
    {
        foreach (var to in Enum.GetValues<EventStatus>())
        foreach (var role in Enum.GetValues<Role>())
        {
            Assert.False(EventTransitions.IsAllowed(final, to, role));
        }
    }

    [Fact]
    public void Allowed_targets_lists_what_a_role_may_do_from_a_state()
    {
        var targets = EventTransitions.AllowedTargets(EventStatus.InProgress, Role.Technician);

        Assert.Equal(
            new[] { EventStatus.WaitingForInfo, EventStatus.Paused, EventStatus.Resolved }.OrderBy(s => s),
            targets.OrderBy(s => s));
    }
}
