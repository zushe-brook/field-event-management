using FieldEvents.Agent.Forwarding;
using FieldEvents.Agent.Outbox;
using Microsoft.Extensions.Time.Testing;

namespace FieldEvents.Agent.Tests;

public sealed class OutboxDispatcherTests : IAsyncLifetime
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"outbox-{Guid.NewGuid():N}.db");
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero));
    private readonly ScriptedForwarder _forwarder = new();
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

    private OutboxDispatcher Dispatcher() => new(_outbox, _forwarder, _clock);

    private async Task<OutboxMessage> Store(string sourceEventId)
    {
        var m = new OutboxMessage(Guid.NewGuid(), "sensor-12", sourceEventId, $$"""{"id":"{{sourceEventId}}"}""", _clock.GetUtcNow());
        await _outbox.TryAddAsync(m);
        _clock.Advance(TimeSpan.FromMilliseconds(10));
        return m;
    }

    [Fact]
    public async Task A_delivered_message_is_marked_as_sent()
    {
        await Store("e-1");
        _forwarder.Next(ForwardResult.Delivered());

        await Dispatcher().DispatchOnceAsync(CancellationToken.None);

        Assert.Empty(await _outbox.GetDueAsync(_clock.GetUtcNow().AddDays(1), 10));
    }

    [Fact]
    public async Task When_the_server_is_unavailable_the_message_waits_and_later_messages_keep_their_order()
    {
        var first = await Store("e-1");
        await Store("e-2");
        _forwarder.Next(ForwardResult.RetryLater("503 Service Unavailable"));

        await Dispatcher().DispatchOnceAsync(CancellationToken.None);

        Assert.Single(_forwarder.Sent); // e-2 was not tried after the server failed
        Assert.Equal([first.Id], (await _outbox.GetDueAsync(_clock.GetUtcNow().AddSeconds(1), 10)).Take(1).Select(m => m.Id));
        Assert.Equal(1, (await _outbox.GetDueAsync(_clock.GetUtcNow().AddSeconds(1), 10))[0].Attempts);
        Assert.DoesNotContain(first.Id, (await _outbox.GetDueAsync(_clock.GetUtcNow(), 10)).Select(m => m.Id));
    }

    [Fact]
    public async Task A_rejected_message_is_dead_lettered_and_the_next_one_is_sent()
    {
        await Store("bad");
        await Store("good");
        _forwarder.Next(ForwardResult.Rejected("400 Bad Request"));
        _forwarder.Next(ForwardResult.Delivered());

        await Dispatcher().DispatchOnceAsync(CancellationToken.None);

        Assert.Equal(2, _forwarder.Sent.Count);
        Assert.Empty(await _outbox.GetDueAsync(_clock.GetUtcNow().AddDays(1), 10));
    }

    private sealed class ScriptedForwarder : IEventForwarder
    {
        private readonly Queue<ForwardResult> _results = new();
        public List<string> Sent { get; } = [];

        public void Next(ForwardResult result) => _results.Enqueue(result);

        public Task<ForwardResult> ForwardAsync(string payload, CancellationToken cancellationToken)
        {
            Sent.Add(payload);
            return Task.FromResult(_results.Dequeue());
        }
    }
}
