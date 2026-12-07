using Microsoft.AspNetCore.Identity;

namespace FieldEvents.Infrastructure.Identity;

/// <summary>A dispatcher or technician. Roles are kept in the ASP.NET Identity role tables.</summary>
public sealed class AppUser : IdentityUser<Guid>
{
    public string? DisplayName { get; set; }
    public DateTimeOffset? LastSeenAt { get; set; }
}

public static class Roles
{
    public const string Dispatcher = "Dispatcher";
    public const string Technician = "Technician";
}
