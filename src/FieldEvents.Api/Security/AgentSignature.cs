using FieldEvents.Contracts.Signing;

namespace FieldEvents.Api.Security;

public sealed class AgentCredential
{
    public string Id { get; set; } = "";
    public string Secret { get; set; } = "";
}

/// <summary>Verifies that a request was signed by a known Agent, with the same HMAC scheme the sources use (section 10.13).</summary>
public sealed class AgentSignatureVerifier(IConfiguration configuration, TimeProvider clock)
{
    private readonly List<AgentCredential> _agents = configuration.GetSection("Agents").Get<List<AgentCredential>>() ?? [];

    public bool IsValid(HttpRequest request, string body)
    {
        var agentId = request.Headers[SignatureHeaders.AgentId].ToString();
        var agent = _agents.FirstOrDefault(a => a.Id == agentId);
        return agent is not null
            && SignedRequest.Verify(agent.Secret, request.Headers[SignatureHeaders.Timestamp], request.Headers[SignatureHeaders.Signature], body, clock.GetUtcNow())
               == SignatureCheck.Valid;
    }
}
