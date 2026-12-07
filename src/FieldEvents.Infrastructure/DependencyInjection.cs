using FieldEvents.Application.Events;
using FieldEvents.Infrastructure.Identity;
using FieldEvents.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEvents.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<EventsDbContext>(o => o.UseSqlServer(configuration.GetConnectionString("Events")));
        services.AddIdentityCore<AppUser>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<EventsDbContext>();

        services.AddScoped<IEventRepository, EfEventRepository>();
        services.AddScoped<IEventQueries, EfEventQueries>();
        services.AddHostedService<DatabaseInitializer>();
        return services;
    }
}
