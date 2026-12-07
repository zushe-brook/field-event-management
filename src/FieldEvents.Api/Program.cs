using FieldEvents.Api;
using FieldEvents.Api.Endpoints;
using FieldEvents.Api.Realtime;
using FieldEvents.Api.Security;
using FieldEvents.Application.Events;
using FieldEvents.Infrastructure;
using FieldEvents.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;

services.AddSingleton(TimeProvider.System);
services.AddInfrastructure(builder.Configuration);
services.AddScoped<ReceiveEventHandler>();
services.AddSingleton<AgentSignatureVerifier>();

// Real time
services.AddSignalR();
services.AddSingleton<IEventNotifier, SignalREventNotifier>();

// Users: a short-lived JWT with a role claim (section 8.1)
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
services.AddSingleton(jwt);
services.AddSingleton<TokenService>();
services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = jwt.Issuer,
        ValidAudience = jwt.Audience,
        IssuerSigningKey = jwt.Key(),
        NameClaimType = "name",
        RoleClaimType = "role",
    };
    // Browsers cannot set headers on a WebSocket, so SignalR sends the token in the query string.
    o.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            if (context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                context.Token = context.Request.Query["access_token"];
            return Task.CompletedTask;
        },
    };
});
services.AddAuthorizationBuilder()
    .AddPolicy(Policies.Dispatcher, p => p.RequireRole(Roles.Dispatcher))
    .AddPolicy(Policies.Technician, p => p.RequireRole(Roles.Technician));
services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapAuthEndpoints();
app.MapEventEndpoints();
app.MapSkeletonEndpoints();
app.MapHub<EventsHub>("/hubs/events");

app.Run();

public partial class Program;
