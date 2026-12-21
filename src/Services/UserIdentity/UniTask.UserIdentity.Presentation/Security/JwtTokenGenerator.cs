using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using UniTask.UserIdentity.Application.Ports;
using UniTask.UserIdentity.Domain.Aggregates;

namespace UniTask.UserIdentity.Presentation.Security;

internal sealed class JwtTokenGenerator(IOptions<JwtOptions> options) : IJwtTokenGenerator
{
    private readonly JwtOptions _options = options.Value;

    public TokenPair GenerateTokenPair(User user)
    {
        var nowUtc = DateTime.UtcNow;
        var accessExpiresUtc = nowUtc.AddMinutes(_options.AccessTokenMinutes);
        var refreshExpiresUtc = new DateTimeOffset(nowUtc.AddDays(_options.RefreshTokenDays), TimeSpan.Zero);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        claims.AddRange(user.Roles.Select(role => new Claim("role", role)));
        claims.AddRange(user.Scopes.Select(scope => new Claim("scope", scope)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: nowUtc,
            expires: accessExpiresUtc,
            signingCredentials: credentials);

        var accessToken = new JwtSecurityTokenHandler().WriteToken(token);
        var refreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

        return new TokenPair(
            accessToken,
            new DateTimeOffset(accessExpiresUtc, TimeSpan.Zero),
            refreshToken,
            refreshExpiresUtc);
    }

    public string HashRefreshToken(string rawRefreshToken)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawRefreshToken));
        return Convert.ToHexString(hash);
    }
}
