using System.Net;
using System.Text;
using FieldEvents.Contracts.Signing;

namespace FieldEvents.Agent.Forwarding;

public enum ForwardOutcome
{
    Delivered,
    RetryLater,
    Rejected,
}

public sealed record ForwardResult(ForwardOutcome Outcome, string? Error)
{
    public static ForwardResult Delivered() => new(ForwardOutcome.Delivered, null);
    public static ForwardResult RetryLater(string error) => new(ForwardOutcome.RetryLater, error);
    public static ForwardResult Rejected(string error) => new(ForwardOutcome.Rejected, error);
}

/// <summary>The transport from the Agent to the server. A RabbitMQ implementation could replace HTTP here.</summary>
public interface IEventForwarder
{
    Task<ForwardResult> ForwardAsync(string payload, CancellationToken cancellationToken);
}

/// <summary>The Agent's own identity toward the server.</summary>
public sealed class AgentIdentity
{
    public required string AgentId { get; init; }
    public required string Secret { get; init; }
}

/// <summary>Posts each event to the server over HTTPS, signed with the Agent's secret.</summary>
public sealed class HttpEventForwarder(HttpClient http, AgentIdentity identity, TimeProvider clock) : IEventForwarder
{
    public async Task<ForwardResult> ForwardAsync(string payload, CancellationToken cancellationToken)
    {
        var timestamp = clock.GetUtcNow().ToUnixTimeSeconds();
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/events")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add(SignatureHeaders.AgentId, identity.AgentId);
        request.Headers.Add(SignatureHeaders.Timestamp, timestamp.ToString());
        request.Headers.Add(SignatureHeaders.Signature, SignedRequest.Sign(identity.Secret, timestamp, payload));

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            return Classify(response.StatusCode);
        }
        catch (HttpRequestException e)
        {
            return ForwardResult.RetryLater(e.Message);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ForwardResult.RetryLater("Timeout");
        }
    }

    private static ForwardResult Classify(HttpStatusCode status)
    {
        var code = (int)status;
        if (code is >= 200 and < 300) return ForwardResult.Delivered();
        if (code >= 500 || status is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests)
            return ForwardResult.RetryLater($"{code} {status}");
        return ForwardResult.Rejected($"{code} {status}");
    }
}
