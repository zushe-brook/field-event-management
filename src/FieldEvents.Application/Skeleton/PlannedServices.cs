using FieldEvents.Domain.Events;

namespace FieldEvents.Application.Skeleton;

// The services planned beyond the end-to-end flow. Each interface marks an extension point named
// in docs/architecture.md; each stub shows where its implementation goes. None is wired up yet.

public enum ClaimMode
{
    RequiresApproval,
    FirstComeFirstServed,
}

/// <summary>What happens when a technician claims an unassigned event (section 5.4).</summary>
public interface IClaimPolicy
{
    ClaimMode Mode { get; }
    Task ClaimAsync(FieldEvent fieldEvent, Actor technician, CancellationToken cancellationToken);
}

/// <summary>Tracks which users hold an open real-time connection (section 7.2). Moves to Redis when the server scales out.</summary>
public interface IPresenceTracker
{
    Task UserConnectedAsync(Guid userId, string connectionId);
    Task UserDisconnectedAsync(Guid userId, string connectionId);
    bool IsConnected(Guid userId);
}

/// <summary>Sends a Web Push notification to every device a user subscribed (section 7.4).</summary>
public interface IPushNotificationSender
{
    Task SendAsync(Guid userId, string title, string url, CancellationToken cancellationToken);
}

/// <summary>An escalation channel, such as email, for events not acknowledged in time (section 7.6).</summary>
public interface INotificationChannel
{
    Task NotifyAsync(Guid userId, string subject, string message, CancellationToken cancellationToken);
}

public sealed class RequiresApprovalClaimPolicy : IClaimPolicy
{
    public ClaimMode Mode => ClaimMode.RequiresApproval;
    public Task ClaimAsync(FieldEvent fieldEvent, Actor technician, CancellationToken cancellationToken) => throw new NotImplementedException();
}

public sealed class FirstComeFirstServedClaimPolicy : IClaimPolicy
{
    public ClaimMode Mode => ClaimMode.FirstComeFirstServed;
    public Task ClaimAsync(FieldEvent fieldEvent, Actor technician, CancellationToken cancellationToken) => throw new NotImplementedException();
}

public sealed class WebPushNotificationSender : IPushNotificationSender
{
    public Task SendAsync(Guid userId, string title, string url, CancellationToken cancellationToken) => throw new NotImplementedException();
}

public sealed class EmailNotificationChannel : INotificationChannel
{
    public Task NotifyAsync(Guid userId, string subject, string message, CancellationToken cancellationToken) => throw new NotImplementedException();
}
