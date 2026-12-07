using System.Net;
using System.Net.Http.Json;

namespace FieldEvents.Api.IntegrationTests;

/// <summary>Permissions are enforced by the server, not only by the client.</summary>
[Collection(nameof(ApiCollection))]
public sealed class AuthorizationTests(ApiFactory api)
{
    [Fact]
    public async Task A_wrong_password_does_not_get_a_token()
    {
        var response = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new { userName = "dispatcher", password = "wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task The_event_list_requires_a_token()
    {
        var response = await api.CreateClient().GetAsync("/api/events");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_technician_cannot_see_the_dispatchers_list_of_all_events()
    {
        var technician = await api.ClientForAsync("technician", ApiFactory.TechnicianPassword);

        var response = await technician.GetAsync("/api/events");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("POST", "/api/events/00000000-0000-0000-0000-000000000001/assign")]
    [InlineData("POST", "/api/events/00000000-0000-0000-0000-000000000001/priority")]
    [InlineData("PUT", "/api/settings/claim-mode")]
    [InlineData("GET", "/api/technicians")]
    public async Task Skeleton_endpoints_for_the_dispatcher_answer_501(string method, string url)
    {
        var dispatcher = await api.ClientForAsync("dispatcher", ApiFactory.DispatcherPassword);

        var response = await dispatcher.SendAsync(new HttpRequestMessage(new HttpMethod(method), url) { Content = JsonContent.Create(new { }) });

        Assert.Equal(HttpStatusCode.NotImplemented, response.StatusCode);
    }

    [Theory]
    [InlineData("POST", "/api/events/00000000-0000-0000-0000-000000000001/status")]
    [InlineData("POST", "/api/events/00000000-0000-0000-0000-000000000001/comments")]
    [InlineData("POST", "/api/events/00000000-0000-0000-0000-000000000001/claims")]
    public async Task Skeleton_endpoints_for_the_technician_answer_501(string method, string url)
    {
        var technician = await api.ClientForAsync("technician", ApiFactory.TechnicianPassword);

        var response = await technician.SendAsync(new HttpRequestMessage(new HttpMethod(method), url) { Content = JsonContent.Create(new { }) });

        Assert.Equal(HttpStatusCode.NotImplemented, response.StatusCode);
    }
}
