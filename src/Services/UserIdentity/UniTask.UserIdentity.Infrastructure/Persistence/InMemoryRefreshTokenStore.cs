using System.Collections.Concurrent;
using UniTask.UserIdentity.Application.Ports;
using UniTask.UserIdentity.Domain.Entities;

namespace UniTask.UserIdentity.Infrastructure.Persistence;

internal sealed class InMemoryRefreshTokenStore : IRefreshTokenStore
{
    private readonly ConcurrentDictionary<string, RefreshToken> _tokensByHash = new(StringComparer.Ordinal);

    public Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken = default)
    {
        _tokensByHash[refreshToken.TokenHash] = refreshToken;
        return Task.CompletedTask;
    }

    public Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken = default)
    {
        _tokensByHash.TryGetValue(tokenHash, out var token);
        return Task.FromResult(token);
    }

    public Task RevokeFamilyAsync(
        Guid familyId,
        DateTimeOffset revokedAtUtc,
        CancellationToken cancellationToken = default)
    {
        foreach (var token in _tokensByHash.Values.Where(token => token.FamilyId == familyId))
        {
            token.Revoke(revokedAtUtc);
        }

        return Task.CompletedTask;
    }
}
