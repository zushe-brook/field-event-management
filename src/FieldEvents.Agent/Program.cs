using FieldEvents.Agent;
using FieldEvents.Agent.Forwarding;
using FieldEvents.Agent.Ingress;
using FieldEvents.Agent.Outbox;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;

services.Configure<AgentOptions>(builder.Configuration.GetSection("Agent"));
services.AddSingleton(TimeProvider.System);

// Ingress
services.AddSingleton<ISourceRegistry, OptionsSourceRegistry>();
services.AddSingleton<SourceAuthenticator>();
services.AddSingleton<ISourceAdapter, GenericJsonAdapter>();

// Outbox and forwarding
services.AddSingleton<IOutbox>(sp => new SqliteOutbox($"Data Source={sp.GetRequiredService<IOptions<AgentOptions>>().Value.OutboxPath}"));
services.AddSingleton(sp =>
{
    var o = sp.GetRequiredService<IOptions<AgentOptions>>().Value;
    return new AgentIdentity { AgentId = o.AgentId, Secret = o.Secret };
});
services.AddHttpClient<IEventForwarder, HttpEventForwarder>((sp, http) =>
    http.BaseAddress = new Uri(sp.GetRequiredService<IOptions<AgentOptions>>().Value.ServerUrl));
services.AddTransient<OutboxDispatcher>();
services.AddHostedService<ForwardingWorker>();

var app = builder.Build();

if (app.Services.GetRequiredService<IOutbox>() is SqliteOutbox sqlite)
    await sqlite.InitializeAsync();

app.UseHttpsRedirection();
app.MapPost("/events", IngressEndpoint.ReceiveAsync);

app.Run();

public partial class Program;
