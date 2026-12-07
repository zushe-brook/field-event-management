using FieldEvents.Api.Security;
using FieldEvents.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace FieldEvents.Api.Endpoints;

public static class AuthEndpoints
{
    public sealed record LoginRequest(string UserName, string Password);

    public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, string Role);

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/login", async (LoginRequest request, UserManager<AppUser> users, TokenService tokens) =>
        {
            var user = await users.FindByNameAsync(request.UserName);
            if (user is null || !await users.CheckPasswordAsync(user, request.Password))
                return Results.Unauthorized();

            var role = (await users.GetRolesAsync(user)).Single();
            var (token, expiresAt) = tokens.Issue(user.Id, user.UserName!, role);
            return Results.Ok(new LoginResponse(token, expiresAt, role));
        });
    }
}
