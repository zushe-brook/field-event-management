using Microsoft.AspNetCore.SignalR.Client;

namespace FieldEvents.Api.IntegrationTests;

/// <summary>The end of the end-to-end flow: a connected dispatcher is told about the new event in real time.</summary>
[Collection(nameof(ApiCollection))]
public sealed class DispatcherNotificationTests(ApiFactory api)
{
    private async Task<HubConnection> ConnectAsync(string userName, string password)
    {
        var token = await api.LoginAsync(userName, password);
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(api.Server.BaseAddress, "/hubs/events"), o =>
            {
                o.HttpMessageHandlerFactory = _ => api.Server.CreateHandler();
                o.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();
        await connection.StartAsync();
        return connection;
    }

    [Fact]
    public async Task A_connected_dispatcher_receives_the_new_event()
    {
        await using var dispatcher = await ConnectAsync("dispatcher", ApiFactory.DispatcherPassword);
        var received = new TaskCompletionSource<EventCreated>();
        dispatcher.On<EventCreated>("EventCreated", e => received.TrySetResult(e));

        var forwarded = EventIntakeTests.NewForwarded("Notify the dispatcher");
        await api.CreateClient().SendAsync(EventIntakeTests.SignedPost(forwarded));

        var e = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal("Notify the dispatcher", e.Title);
        Assert.Equal("New", e.Status);
    }

    [Fact]
    public async Task A_technician_does_not_receive_events_meant_for_dispatchers()
    {
        await using var technician = await ConnectAsync("technician", ApiFactory.TechnicianPassword);
        var received = false;
        technician.On<EventCreated>("EventCreated", _ => received = true);

        await api.CreateClient().SendAsync(EventIntakeTests.SignedPost(EventIntakeTests.NewForwarded()));
        await Task.Delay(TimeSpan.FromSeconds(1));

        Assert.False(received);
    }

    [Fact]
    public async Task Connecting_without_a_token_is_refused()
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(api.Server.BaseAddress, "/hubs/events"), o => o.HttpMessageHandlerFactory = _ => api.Server.CreateHandler())
            .Build();

        await Assert.ThrowsAnyAsync<Exception>(() => connection.StartAsync());
    }

    private sealed record EventCreated(Guid Id, string Title, string Status);
}
