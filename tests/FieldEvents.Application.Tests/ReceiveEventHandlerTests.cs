using FieldEvents.Application.Events;
using FieldEvents.Contracts;
using FieldEvents.Domain.Events;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace FieldEvents.Application.Tests;

public class ReceiveEventHandlerTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeRepository _repository = new();
    private readonly FakeNotifier _notifier = new();

    private ReceiveEventHandler Handler() => new(_repository, _notifier, _clock, NullLogger<ReceiveEventHandler>.Instance);

    private ForwardedEvent Forwarded(string priority = "High") => new(
        IdempotencyKey: Guid.NewGuid(),
        SourceId: "sensor-12",
        SourceType: "Sensor",
        SourceEventId: "evt-1001",
        Title: "Pump pressure low",
        Description: "Pressure under threshold at station 4",
        Priority: priority,
        OccurredAt: _clock.GetUtcNow().AddMinutes(-1),
        ReceivedAt: _clock.GetUtcNow().AddSeconds(-2),
        Latitude: 31.7683m,
        Longitude: 35.2137m,
        LocationText: "Station 4");

    [Fact]
    public async Task A_new_event_is_saved_as_New_and_dispatchers_are_notified()
    {
        var forwarded = Forwarded();

        var result = await Handler().HandleAsync(forwarded, CancellationToken.None);

        Assert.Equal(ReceiveOutcome.Created, result.Outcome);
        var saved = Assert.Single(_repository.Saved);
        Assert.Equal(result.EventId, saved.Id);
        Assert.Equal(EventStatus.New, saved.Status);
        Assert.Equal(forwarded.IdempotencyKey, saved.IdempotencyKey);
        Assert.Equal(new EventSource("sensor-12", "Sensor"), saved.Source);
        Assert.Equal(Priority.High, saved.Priority);
        Assert.Equal(forwarded.ReceivedAt, saved.ReceivedAt);

        var notified = Assert.Single(_notifier.Notified);
        Assert.Equal(saved.Id, notified.Id);
        Assert.Equal("Pump pressure low", notified.Title);
        Assert.Equal("New", notified.Status);
    }

    [Fact]
    public async Task An_event_already_received_is_reported_as_a_duplicate_and_not_notified_again()
    {
        _repository.RejectAsDuplicate = true;

        var result = await Handler().HandleAsync(Forwarded(), CancellationToken.None);

        Assert.Equal(ReceiveOutcome.Duplicate, result.Outcome);
        Assert.Empty(_notifier.Notified);
    }

    [Fact]
    public async Task A_failed_notification_does_not_undo_the_saved_event()
    {
        _notifier.Fail = true;

        var result = await Handler().HandleAsync(Forwarded(), CancellationToken.None);

        Assert.Equal(ReceiveOutcome.Created, result.Outcome);
        Assert.Single(_repository.Saved);
    }

    [Fact]
    public async Task An_unknown_priority_is_rejected()
    {
        var result = await Handler().HandleAsync(Forwarded(priority: "Urgentish"), CancellationToken.None);

        Assert.Equal(ReceiveOutcome.Invalid, result.Outcome);
        Assert.Empty(_repository.Saved);
    }

    private sealed class FakeRepository : IEventRepository
    {
        public bool RejectAsDuplicate { get; set; }
        public List<FieldEvent> Saved { get; } = [];

        public Task<bool> TryAddAsync(FieldEvent fieldEvent, CancellationToken cancellationToken)
        {
            if (RejectAsDuplicate) return Task.FromResult(false);
            Saved.Add(fieldEvent);
            return Task.FromResult(true);
        }
    }

    private sealed class FakeNotifier : IEventNotifier
    {
        public bool Fail { get; set; }
        public List<EventSummary> Notified { get; } = [];

        public Task EventCreatedAsync(EventSummary summary, CancellationToken cancellationToken)
        {
            if (Fail) throw new InvalidOperationException("SignalR is down");
            Notified.Add(summary);
            return Task.CompletedTask;
        }
    }
}
