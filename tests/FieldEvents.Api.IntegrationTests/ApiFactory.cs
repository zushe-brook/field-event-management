using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.MsSql;

namespace FieldEvents.Api.IntegrationTests;

/// <summary>Starts a real SQL Server in Docker once for all tests, and the API in memory against it.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AgentId = "agent-1";
    public const string AgentSecret = "integration-agent-secret-of-sufficient-length";
    public const string DispatcherPassword = "Dispatcher-Test-1";
    public const string TechnicianPassword = "Technician-Test-1";

    private readonly MsSqlContainer _sql = new MsSqlBuilder().WithImage("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public async Task InitializeAsync() => await _sql.StartAsync();

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _sql.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Events", _sql.GetConnectionString());
        builder.UseSetting("Jwt:SigningKey", "integration-jwt-signing-key-of-at-least-32-bytes!");
        builder.UseSetting("Agents:0:Id", AgentId);
        builder.UseSetting("Agents:0:Secret", AgentSecret);
        builder.UseSetting("SeedUsers:0:UserName", "dispatcher");
        builder.UseSetting("SeedUsers:0:Password", DispatcherPassword);
        builder.UseSetting("SeedUsers:0:Role", "Dispatcher");
        builder.UseSetting("SeedUsers:1:UserName", "technician");
        builder.UseSetting("SeedUsers:1:Password", TechnicianPassword);
        builder.UseSetting("SeedUsers:1:Role", "Technician");
    }

    public async Task<string> LoginAsync(string userName, string password)
    {
        var response = await CreateClient().PostAsJsonAsync("/api/auth/login", new { userName, password });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken;
    }

    public async Task<HttpClient> ClientForAsync(string userName, string password)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(userName, password));
        return client;
    }

    private sealed record LoginResponse(string AccessToken);
}

[CollectionDefinition(nameof(ApiCollection))]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>;
