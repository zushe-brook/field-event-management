using FieldEvents.Agent.Outbox;

namespace FieldEvents.Agent.Tests;

public class RetryScheduleTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(4, 8)]
    public void The_wait_doubles_after_each_failed_attempt(int attempts, int expectedSeconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), RetrySchedule.DelayAfter(attempts));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(100)]
    public void The_wait_never_exceeds_five_minutes(int attempts)
    {
        Assert.Equal(TimeSpan.FromMinutes(5), RetrySchedule.DelayAfter(attempts));
    }
}
