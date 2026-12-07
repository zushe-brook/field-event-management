using FieldEvents.Agent.Ingress;
using Microsoft.Extensions.Options;

namespace FieldEvents.Agent;

/// <summary>The "Agent" configuration section. Secrets come from user secrets or environment variables, never from git.</summary>
public sealed class AgentOptions
{
    public string AgentId { get; set; } = "";
    public string Secret { get; set; } = "";
    public string ServerUrl { get; set; } = "";
    public string OutboxPath { get; set; } = "outbox.db";
    public List<SourceDefinition> Sources { get; set; } = [];
}

/// <summary>Reads sources from configuration; changes to the file apply without a restart.</summary>
public sealed class OptionsSourceRegistry(IOptionsMonitor<AgentOptions> options) : ISourceRegistry
{
    public SourceDefinition? Find(string sourceId) => options.CurrentValue.Sources.FirstOrDefault(s => s.Id == sourceId);
}
