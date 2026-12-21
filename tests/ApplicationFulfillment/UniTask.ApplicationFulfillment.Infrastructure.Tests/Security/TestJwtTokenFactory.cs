using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace UniTask.ApplicationFulfillment.Infrastructure.Tests.Security;

public static class TestJwtTokenFactory
{
    public const string Issuer = "https://auth.unitask.local";
    public const string Audience = "unitask-api";
    public const string SigningKey = "Integration_Test_Only_Super_Strong_256Bit_Signing_Key_2026!";

    public static string CreateToken(
        Guid userId,
        string email = "student@unitask.local",
        IEnumerable<string>? roles = null,
        IEnumerable<string>? scopes = null,
        DateTime? notBeforeUtc = null,
        DateTime? expiresUtc = null,
        string? signingKeyOverride = null)
    {
        var now = DateTime.UtcNow;
        var nbf = notBeforeUtc ?? now.AddMinutes(-1);
        var exp = expiresUtc ?? now.AddMinutes(15);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(JwtRegisteredClaimNames.Email, email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        foreach (var role in roles ?? ["Customer"])
        {
            claims.Add(new Claim("role", role));
        }

        foreach (var scope in scopes ?? [])
        {
            claims.Add(new Claim("scope", scope));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKeyOverride ?? SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            notBefore: nbf,
            expires: exp,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public static string CreateExpiredToken(Guid userId)
    {
        var now = DateTime.UtcNow;
        return CreateToken(
            userId: userId,
            notBeforeUtc: now.AddMinutes(-15),
            expiresUtc: now.AddMinutes(-5));
    }

    public static string CreateTokenWithInvalidSignature(Guid userId)
    {
        const string wrongKey = "Attacker_Forged_Wrong_Signing_Key_Also_At_Least_32_Chars_Long!";
        return CreateToken(userId: userId, signingKeyOverride: wrongKey);
    }
}
