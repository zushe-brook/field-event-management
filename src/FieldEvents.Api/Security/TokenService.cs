using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FieldEvents.Api.Security;

public sealed class JwtOptions
{
    public string Issuer { get; set; } = "field-events";
    public string Audience { get; set; } = "field-events";
    public string SigningKey { get; set; } = "";
    public int LifetimeMinutes { get; set; } = 15;

    public SymmetricSecurityKey Key()
    {
        if (Encoding.UTF8.GetByteCount(SigningKey) < 32)
            throw new InvalidOperationException("Jwt:SigningKey must be configured with at least 32 bytes.");
        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey));
    }
}

/// <summary>Issues the short-lived access token after a successful login (section 8.1).</summary>
public sealed class TokenService(JwtOptions options, TimeProvider clock)
{
    public (string Token, DateTimeOffset ExpiresAt) Issue(Guid userId, string userName, string role)
    {
        var expiresAt = clock.GetUtcNow().AddMinutes(options.LifetimeMinutes);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            Expires = expiresAt.UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
                new Claim(JwtRegisteredClaimNames.Name, userName),
                new Claim("role", role),
            ]),
            SigningCredentials = new SigningCredentials(options.Key(), SecurityAlgorithms.HmacSha256),
        });
        return (token, expiresAt);
    }
}
