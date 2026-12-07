using FieldEvents.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FieldEvents.Infrastructure.Persistence;

public sealed class SeedUser
{
    public string UserName { get; set; } = "";
    public string Password { get; set; } = "";
    public string Role { get; set; } = "";
}

/// <summary>
/// Creates the database and the demo users when the server starts. The schema is created with
/// EnsureCreated rather than migrations, to keep the assignment small (README, Decisions).
/// </summary>
public sealed class DatabaseInitializer(IServiceProvider services, IConfiguration configuration) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EventsDbContext>();
        await db.Database.EnsureCreatedAsync(cancellationToken);

        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in new[] { Roles.Dispatcher, Roles.Technician })
        {
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole<Guid>(role));
        }

        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        foreach (var seed in configuration.GetSection("SeedUsers").Get<List<SeedUser>>() ?? [])
        {
            if (await users.FindByNameAsync(seed.UserName) is not null) continue;
            var user = new AppUser { UserName = seed.UserName, DisplayName = seed.UserName };
            var created = await users.CreateAsync(user, seed.Password);
            if (!created.Succeeded)
                throw new InvalidOperationException($"Could not create seed user {seed.UserName}: {string.Join("; ", created.Errors.Select(e => e.Description))}");
            await users.AddToRoleAsync(user, seed.Role);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
