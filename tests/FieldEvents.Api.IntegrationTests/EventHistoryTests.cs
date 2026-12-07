using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace FieldEvents.Api.IntegrationTests;

/// <summary>The dispatcher can open an event and see its status history.</summary>
[Collection(nameof(ApiCollection))]
public sealed class EventHistoryTests(ApiFactory api)
{
    [Fact]
    public async Task An_events_details_include_its_status_history()
    {
        var created = await api.CreateClient().SendAsync(EventIntakeTests.SignedPost(EventIntakeTests.NewForwarded("With history")));
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var dispatcher = await api.ClientForAsync("dispatcher", ApiFactory.DispatcherPassword);

        var details = await dispatcher.GetFromJsonAsync<JsonElement>($"/api/events/{id}");

        Assert.Equal("With history", details.GetProperty("event").GetProperty("title").GetString());
        var entry = Assert.Single(details.GetProperty("history").EnumerateArray());
        Assert.Equal("Received", entry.GetProperty("type").GetString());
        Assert.Equal("New", entry.GetProperty("toStatus").GetString());
        Assert.Equal(JsonValueKind.Null, entry.GetProperty("changedByUserId").ValueKind);
        Assert.True(entry.GetProperty("changedAt").GetDateTimeOffset() > DateTimeOffset.UtcNow.AddMinutes(-1));
    }

    [Fact]
    public async Task An_unknown_event_is_not_found()
    {
        var dispatcher = await api.ClientForAsync("dispatcher", ApiFactory.DispatcherPassword);

        var response = await dispatcher.GetAsync($"/api/events/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_technician_cannot_open_an_arbitrary_event()
    {
        var technician = await api.ClientForAsync("technician", ApiFactory.TechnicianPassword);

        var response = await technician.GetAsync($"/api/events/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
