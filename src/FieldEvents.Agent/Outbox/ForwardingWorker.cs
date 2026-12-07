namespace FieldEvents.Agent.Outbox;

/// <summary>
/// Runs an outbox pass every second for as long as the Agent runs. Each pass resolves a fresh
/// dispatcher, so the HTTP client from IHttpClientFactory is not held for the life of the process.
/// </summary>
public sealed class ForwardingWorker(IServiceScopeFactory scopes, ILogger<ForwardingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().DispatchOnceAsync(stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Outbox pass failed; it will run again.");
            }
        }
    }
}
