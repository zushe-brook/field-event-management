using FieldEvents.Domain.Events;
using Microsoft.Extensions.Time.Testing;

namespace FieldEvents.Domain.Tests;

public class FieldEventTests
{
    private static readonly Actor Dispatcher = new(Guid.NewGuid(), Role.Dispatcher);
    private static readonly Actor Technician = new(Guid.NewGuid(), Role.Technician);
    private static readonly Actor OtherTechnician = new(Guid.NewGuid(), Role.Technician);

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero));

    private FieldEvent NewEvent() => FieldEvent.Receive(
        id: Guid.NewGuid(),
        idempotencyKey: Guid.NewGuid(),
        source: new EventSource("sensor-12", "Sensor"),
        title: "Pump pressure low",
        description: "Pressure under threshold at station 4",
        location: new Location(31.7683m, 35.2137m, "Station 4"),
        priority: Priority.Normal,
        occurredAt: _clock.GetUtcNow().AddMinutes(-1),
        receivedAt: _clock.GetUtcNow().AddSeconds(-30),
        clock: _clock);

    private FieldEvent InProgressEvent()
    {
        var e = NewEvent();
        e.Assign(Technician.UserId, Dispatcher, _clock);
        e.ChangeStatus(EventStatus.Acknowledged, Technician, _clock);
        e.ChangeStatus(EventStatus.InProgress, Technician, _clock);
        return e;
    }

    [Fact]
    public void A_received_event_starts_as_New_with_one_history_entry()
    {
        var e = NewEvent();

        Assert.Equal(EventStatus.New, e.Status);
        Assert.Null(e.AssignedTechnicianId);
        var entry = Assert.Single(e.History);
        Assert.Equal(HistoryType.Received, entry.Type);
        Assert.Equal(EventStatus.New, entry.ToStatus);
        Assert.Null(entry.ChangedByUserId);
        Assert.Equal(_clock.GetUtcNow(), entry.ChangedAt);
    }

    [Fact]
    public void Dispatcher_assigns_a_new_event_to_a_technician()
    {
        var e = NewEvent();

        e.Assign(Technician.UserId, Dispatcher, _clock);

        Assert.Equal(EventStatus.Assigned, e.Status);
        Assert.Equal(Technician.UserId, e.AssignedTechnicianId);
        var entry = e.History[^1];
        Assert.Equal(HistoryType.Assigned, entry.Type);
        Assert.Equal(Dispatcher.UserId, entry.ChangedByUserId);
        Assert.Equal(new AssignmentDetails(null, Technician.UserId), entry.Details);
    }

    [Fact]
    public void A_technician_cannot_assign()
    {
        var e = NewEvent();

        Assert.Throws<InvalidTransitionException>(() => e.Assign(Technician.UserId, Technician, _clock));
        Assert.Equal(EventStatus.New, e.Status);
    }

    [Fact]
    public void The_assigned_technician_acknowledges_and_starts_work()
    {
        var e = NewEvent();
        e.Assign(Technician.UserId, Dispatcher, _clock);

        e.ChangeStatus(EventStatus.Acknowledged, Technician, _clock);
        e.ChangeStatus(EventStatus.InProgress, Technician, _clock, "On site");

        Assert.Equal(EventStatus.InProgress, e.Status);
        var entry = e.History[^1];
        Assert.Equal(HistoryType.StatusChanged, entry.Type);
        Assert.Equal(new StatusChangeDetails(EventStatus.Acknowledged, EventStatus.InProgress), entry.Details);
        Assert.Equal("On site", entry.Note);
        Assert.Equal(Technician.UserId, entry.ChangedByUserId);
    }

    [Fact]
    public void Another_technician_cannot_act_on_an_event_not_assigned_to_them()
    {
        var e = NewEvent();
        e.Assign(Technician.UserId, Dispatcher, _clock);

        Assert.Throws<NotAssignedTechnicianException>(() => e.ChangeStatus(EventStatus.Acknowledged, OtherTechnician, _clock));
        Assert.Equal(EventStatus.Assigned, e.Status);
    }

    [Fact]
    public void An_illegal_transition_throws_and_changes_nothing()
    {
        var e = NewEvent();
        var historyBefore = e.History.Count;

        var ex = Assert.Throws<InvalidTransitionException>(() => e.ChangeStatus(EventStatus.Resolved, Dispatcher, _clock));

        Assert.Equal(EventStatus.New, ex.From);
        Assert.Equal(EventStatus.Resolved, ex.To);
        Assert.Equal(EventStatus.New, e.Status);
        Assert.Equal(historyBefore, e.History.Count);
    }

    [Fact]
    public void Assigned_is_reached_only_through_Assign()
    {
        var e = NewEvent();

        Assert.Throws<InvalidOperationException>(() => e.ChangeStatus(EventStatus.Assigned, Dispatcher, _clock));
    }

    [Fact]
    public void Transfer_moves_the_event_to_another_technician_who_must_acknowledge()
    {
        var e = InProgressEvent();

        e.Assign(OtherTechnician.UserId, Dispatcher, _clock);

        Assert.Equal(EventStatus.Assigned, e.Status);
        Assert.Equal(OtherTechnician.UserId, e.AssignedTechnicianId);
        Assert.Equal(new AssignmentDetails(Technician.UserId, OtherTechnician.UserId), e.History[^1].Details);
    }

    [Fact]
    public void Transfer_to_the_same_technician_is_rejected()
    {
        var e = InProgressEvent();

        Assert.Throws<InvalidOperationException>(() => e.Assign(Technician.UserId, Dispatcher, _clock));
    }

    [Fact]
    public void Unassigning_returns_the_event_to_New_without_a_technician()
    {
        var e = NewEvent();
        e.Assign(Technician.UserId, Dispatcher, _clock);

        e.Unassign(Dispatcher, _clock);

        Assert.Equal(EventStatus.New, e.Status);
        Assert.Null(e.AssignedTechnicianId);
    }

    [Fact]
    public void Closing_takes_two_steps_resolved_by_the_technician_then_closed_by_the_dispatcher()
    {
        var e = InProgressEvent();

        e.ChangeStatus(EventStatus.Resolved, Technician, _clock);
        Assert.Throws<InvalidTransitionException>(() => e.ChangeStatus(EventStatus.Closed, Technician, _clock));
        e.ChangeStatus(EventStatus.Closed, Dispatcher, _clock);

        Assert.Equal(EventStatus.Closed, e.Status);
    }

    [Fact]
    public void A_closed_event_cannot_change_any_more()
    {
        var e = NewEvent();
        e.ChangeStatus(EventStatus.Cancelled, Dispatcher, _clock);

        Assert.Throws<InvalidTransitionException>(() => e.ChangeStatus(EventStatus.InProgress, Dispatcher, _clock));
        Assert.Throws<InvalidTransitionException>(() => e.Assign(Technician.UserId, Dispatcher, _clock));
    }

    [Fact]
    public void Each_change_is_stamped_with_the_time_it_happened()
    {
        var e = NewEvent();
        _clock.Advance(TimeSpan.FromMinutes(5));

        e.Assign(Technician.UserId, Dispatcher, _clock);

        Assert.Equal(_clock.GetUtcNow(), e.History[^1].ChangedAt);
        Assert.Equal(_clock.GetUtcNow(), e.UpdatedAt);
    }

    [Fact]
    public void Dispatcher_changes_priority_and_the_change_is_recorded()
    {
        var e = NewEvent();

        e.ChangePriority(Priority.Critical, Dispatcher, _clock);

        Assert.Equal(Priority.Critical, e.Priority);
        Assert.Equal(new PriorityChangeDetails(Priority.Normal, Priority.Critical), e.History[^1].Details);
        Assert.Throws<UnauthorizedActionException>(() => e.ChangePriority(Priority.Low, Technician, _clock));
    }
}
