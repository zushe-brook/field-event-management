using System.Text.Json;

namespace FieldEvents.Agent.Ingress;

/// <summary>The uniform JSON format every source reports in. See docs/architecture.md, section 4.2.</summary>
public sealed record SourceEvent(
    string? EventId,
    string? Title,
    string? Description,
    string? Priority,
    DateTimeOffset? OccurredAt,
    SourceLocation? Location);

public sealed record SourceLocation(decimal? Latitude, decimal? Longitude, string? Description);

public sealed record IngressRequest(string? SourceId, string? Timestamp, string? Signature, string Body);

public sealed record MapResult(SourceEvent? Event, IDictionary<string, string[]> Errors)
{
    public bool Succeeded => Event is not null;
}

/// <summary>Authenticates a source and maps its request to <see cref="SourceEvent"/>. A source with its own format or authentication gets its own adapter.</summary>
public interface ISourceAdapter
{
    AuthResult Authenticate(IngressRequest request);
    MapResult Map(string body);
}

public sealed class GenericJsonAdapter(SourceAuthenticator authenticator) : ISourceAdapter
{
    private static readonly string[] Priorities = ["Low", "Normal", "High", "Critical"];

    public AuthResult Authenticate(IngressRequest request) =>
        authenticator.Authenticate(request.SourceId, request.Timestamp, request.Signature, request.Body);

    public MapResult Map(string body)
    {
        SourceEvent? e;
        try
        {
            e = JsonSerializer.Deserialize<SourceEvent>(body, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return Invalid("body", "The body is not valid JSON.");
        }
        if (e is null) return Invalid("body", "The body is empty.");

        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(e.EventId) || e.EventId.Length > 100) errors["eventId"] = ["Required, up to 100 characters."];
        if (string.IsNullOrWhiteSpace(e.Title) || e.Title.Length > 200) errors["title"] = ["Required, up to 200 characters."];
        if (e.Description?.Length > 2000) errors["description"] = ["Up to 2000 characters."];
        if (e.OccurredAt is null) errors["occurredAt"] = ["Required."];

        var priority = e.Priority is null ? "Normal" : Priorities.FirstOrDefault(p => p.Equals(e.Priority, StringComparison.OrdinalIgnoreCase));
        if (priority is null) errors["priority"] = [$"One of: {string.Join(", ", Priorities)}."];

        return errors.Count > 0 ? new MapResult(null, errors) : new MapResult(e with { Priority = priority }, errors);
    }

    private static MapResult Invalid(string field, string message) => new(null, new Dictionary<string, string[]> { [field] = [message] });
}
