using System.Net;
using FieldEvents.Agent.Forwarding;
using FieldEvents.Contracts.Signing;
using Microsoft.Extensions.Time.Testing;

namespace FieldEvents.Agent.Tests;

public class HttpEventForwarderTests
{
    private const string Payload = """{"title":"Pump pressure low"}""";
    private static readonly AgentIdentity Identity = new() { AgentId = "agent-1", Secret = "agent-secret-of-sufficient-length" };
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero));

    private (HttpEventForwarder Forwarder, FakeHandler Handler) Create(Func<HttpResponseMessage> respond)
    {
        var handler = new FakeHandler(respond);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://server.test/") };
        return (new HttpEventForwarder(http, Identity, _clock), handler);
    }

    [Fact]
    public async Task The_request_is_signed_with_the_Agents_identity()
    {
        var (forwarder, handler) = Create(() => new HttpResponseMessage(HttpStatusCode.Created));

        await forwarder.ForwardAsync(Payload, CancellationToken.None);

        var request = handler.Request!;
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/api/events", request.RequestUri!.AbsolutePath);
        Assert.Equal("agent-1", request.Headers.GetValues(SignatureHeaders.AgentId).Single());
        var ts = request.Headers.GetValues(SignatureHeaders.Timestamp).Single();
        var signature = request.Headers.GetValues(SignatureHeaders.Signature).Single();
        Assert.Equal(SignatureCheck.Valid, SignedRequest.Verify(Identity.Secret, ts, signature, handler.Body!, _clock.GetUtcNow()));
        Assert.Equal(Payload, handler.Body);
    }

    [Theory]
    [InlineData(HttpStatusCode.Created, ForwardOutcome.Delivered)]
    [InlineData(HttpStatusCode.OK, ForwardOutcome.Delivered)] // a duplicate the server already has
    [InlineData(HttpStatusCode.InternalServerError, ForwardOutcome.RetryLater)]
    [InlineData(HttpStatusCode.ServiceUnavailable, ForwardOutcome.RetryLater)]
    [InlineData(HttpStatusCode.RequestTimeout, ForwardOutcome.RetryLater)]
    [InlineData(HttpStatusCode.TooManyRequests, ForwardOutcome.RetryLater)]
    [InlineData(HttpStatusCode.BadRequest, ForwardOutcome.Rejected)]
    [InlineData(HttpStatusCode.Unauthorized, ForwardOutcome.Rejected)]
    public async Task The_server_response_decides_what_happens_to_the_message(HttpStatusCode status, ForwardOutcome expected)
    {
        var (forwarder, _) = Create(() => new HttpResponseMessage(status));

        var result = await forwarder.ForwardAsync(Payload, CancellationToken.None);

        Assert.Equal(expected, result.Outcome);
    }

    [Fact]
    public async Task No_connection_means_retry_later()
    {
        var (forwarder, _) = Create(() => throw new HttpRequestException("Connection refused"));

        var result = await forwarder.ForwardAsync(Payload, CancellationToken.None);

        Assert.Equal(ForwardOutcome.RetryLater, result.Outcome);
    }

    private sealed class FakeHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return respond();
        }
    }
}
