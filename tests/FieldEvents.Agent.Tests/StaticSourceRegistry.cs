using FieldEvents.Agent.Ingress;

namespace FieldEvents.Agent.Tests;

internal sealed class StaticSourceRegistry(IEnumerable<SourceDefinition> sources) : ISourceRegistry
{
    public SourceDefinition? Find(string sourceId) => sources.FirstOrDefault(s => s.Id == sourceId);
}
