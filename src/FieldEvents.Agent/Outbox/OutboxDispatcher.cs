using FieldEvents.Agent.Forwarding;

namespace FieldEvents.Agent.Outbox;

/// <summary>One pass over the outbox: forward due messages in order and record the outcome of each.</summary>
public sealed class OutboxDispatcher(IOutbox outbox, IEventForwarder forwarder, TimeProvider clock)
{
    private const int BatchSize = 50;

    public async Task DispatchOnceAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        foreach (var message in await outbox.GetDueAsync(now, BatchSize))
        {
            var result = await forwarder.ForwardAsync(message.Payload, cancellationToken);
            switch (result.Outcome)
            {
                case ForwardOutcome.Delivered:
                    await outbox.MarkSentAsync(message.Id);
                    break;

                case ForwardOutcome.Rejected:
                    await outbox.MarkDeadLetterAsync(message.Id, result.Error ?? "Rejected");
                    break;

                case ForwardOutcome.RetryLater:
                    var attempts = message.Attempts + 1;
                    await outbox.ScheduleRetryAsync(message.Id, attempts, now + RetrySchedule.DelayAfter(attempts), result.Error ?? "Retry");
                    return; // The server is unavailable: later messages wait, keeping their order.
            }
        }
    }
}
