using FieldEvents.Agent.Outbox;

namespace FieldEvents.Agent.Tests;

public sealed class SqliteOutboxTests : IAsyncLifetime
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"outbox-{Guid.NewGuid():N}.db");
    private SqliteOutbox _outbox = null!;

    public async Task InitializeAsync()
    {
        _outbox = new SqliteOutbox($"Data Source={_path}");
        await _outbox.InitializeAsync();
    }

    public Task DisposeAsync()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_path);
        return Task.CompletedTask;
    }

    private static OutboxMessage Message(string sourceEventId, DateTimeOffset receivedAt) =>
        new(Guid.NewGuid(), "sensor-12", sourceEventId, """{"title":"x"}""", receivedAt);

    [Fact]
    public async Task A_stored_message_is_due_immediately()
    {
        var m = Message("e-1", T0);

        Assert.True(await _outbox.TryAddAsync(m));

        var due = Assert.Single(await _outbox.GetDueAsync(T0, 10));
        Assert.Equal(m.Id, due.Id);
        Assert.Equal(m.Payload, due.Payload);
        Assert.Equal(0, due.Attempts);
    }

    [Fact]
    public async Task The_same_source_event_is_stored_only_once()
    {
        Assert.True(await _outbox.TryAddAsync(Message("e-1", T0)));
        Assert.False(await _outbox.TryAddAsync(Message("e-1", T0.AddSeconds(5))));

        Assert.Single(await _outbox.GetDueAsync(T0.AddMinutes(1), 10));
    }

    [Fact]
    public async Task Due_messages_come_in_order_of_arrival()
    {
        await _outbox.TryAddAsync(Message("second", T0.AddSeconds(2)));
        await _outbox.TryAddAsync(Message("first", T0));

        var due = await _outbox.GetDueAsync(T0.AddMinutes(1), 10);

        Assert.Equal(["first", "second"], due.Select(m => m.SourceEventId));
    }

    [Fact]
    public async Task A_sent_message_is_no_longer_due()
    {
        var m = Message("e-1", T0);
        await _outbox.TryAddAsync(m);

        await _outbox.MarkSentAsync(m.Id);

        Assert.Empty(await _outbox.GetDueAsync(T0.AddMinutes(1), 10));
    }

    [Fact]
    public async Task A_message_scheduled_for_retry_waits_until_its_time()
    {
        var m = Message("e-1", T0);
        await _outbox.TryAddAsync(m);

        await _outbox.ScheduleRetryAsync(m.Id, attempts: 1, nextAttemptAt: T0.AddSeconds(1), error: "503");

        Assert.Empty(await _outbox.GetDueAsync(T0, 10));
        var due = Assert.Single(await _outbox.GetDueAsync(T0.AddSeconds(1), 10));
        Assert.Equal(1, due.Attempts);
    }

    [Fact]
    public async Task A_dead_lettered_message_is_never_due_again()
    {
        var m = Message("e-1", T0);
        await _outbox.TryAddAsync(m);

        await _outbox.MarkDeadLetterAsync(m.Id, "400 Bad Request");

        Assert.Empty(await _outbox.GetDueAsync(T0.AddDays(1), 10));
    }

    [Fact]
    public async Task Messages_survive_a_restart_of_the_Agent()
    {
        var m = Message("e-1", T0);
        await _outbox.TryAddAsync(m);

        var reopened = new SqliteOutbox($"Data Source={_path}");
        await reopened.InitializeAsync();

        Assert.Single(await reopened.GetDueAsync(T0, 10));
    }
}
