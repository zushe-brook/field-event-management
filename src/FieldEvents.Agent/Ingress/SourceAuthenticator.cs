using FieldEvents.Contracts.Signing;

namespace FieldEvents.Agent.Ingress;

/// <summary>A source as defined in the Agent's configuration. See docs/architecture.md, section 10.11.</summary>
public sealed class SourceDefinition
{
    public required string Id { get; init; }
    public required string Type { get; init; }
    public required string Secret { get; init; }
}

public interface ISourceRegistry
{
    SourceDefinition? Find(string sourceId);
}

public sealed record AuthResult(bool Succeeded, SourceDefinition? Source, string? Error)
{
    public static AuthResult Success(SourceDefinition source) => new(true, source, null);
    public static AuthResult Failure(string error) => new(false, null, error);
}

/// <summary>Checks that a request comes from a known source and carries a valid, fresh signature.</summary>
public sealed class SourceAuthenticator(ISourceRegistry sources, TimeProvider clock)
{
    public AuthResult Authenticate(string? sourceId, string? timestamp, string? signature, string body)
    {
        var source = sourceId is null ? null : sources.Find(sourceId);
        if (source is null)
            return AuthResult.Failure("Unknown source.");

        var check = SignedRequest.Verify(source.Secret, timestamp, signature, body, clock.GetUtcNow());
        return check == SignatureCheck.Valid ? AuthResult.Success(source) : AuthResult.Failure(check.ToString());
    }
}
