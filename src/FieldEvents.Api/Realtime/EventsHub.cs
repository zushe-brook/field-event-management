using FieldEvents.Application.Events;
using FieldEvents.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace FieldEvents.Api.Realtime;

/// <summary>
/// The real-time channel to connected users (section 7). Dispatchers join one group; each
/// technician joins only their own, so a technician never receives other people's events.
/// </summary>
[Authorize]
public sealed class EventsHub : Hub
{
    public const string Dispatchers = "dispatchers";

    public static string TechnicianGroup(string userId) => $"technician:{userId}";

    public override async Task OnConnectedAsync()
    {
        var group = Context.User!.IsInRole(Roles.Dispatcher) ? Dispatchers : TechnicianGroup(Context.UserIdentifier!);
        await Groups.AddToGroupAsync(Context.ConnectionId, group);
        await base.OnConnectedAsync();
    }
}

/// <summary>Sends new events to the dispatchers group.</summary>
public sealed class SignalREventNotifier(IHubContext<EventsHub> hub) : IEventNotifier
{
    public Task EventCreatedAsync(EventSummary summary, CancellationToken cancellationToken) =>
        hub.Clients.Group(EventsHub.Dispatchers).SendAsync("EventCreated", summary, cancellationToken);
}
