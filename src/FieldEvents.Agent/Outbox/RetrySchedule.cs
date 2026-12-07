namespace FieldEvents.Agent.Outbox;

/// <summary>Exponential backoff for forwarding: 1 s, 2 s, 4 s and so on, capped at five minutes.</summary>
public static class RetrySchedule
{
    private static readonly TimeSpan Max = TimeSpan.FromMinutes(5);

    public static TimeSpan DelayAfter(int attempts)
    {
        if (attempts >= 10) return Max; // 2^9 seconds is already above the cap.
        var delay = TimeSpan.FromSeconds(Math.Pow(2, attempts - 1));
        return delay < Max ? delay : Max;
    }
}
