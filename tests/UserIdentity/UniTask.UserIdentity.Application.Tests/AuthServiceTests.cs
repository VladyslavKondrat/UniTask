using System.Security.Cryptography;
using System.Text;
using UniTask.UserIdentity.Application.Features.Auth;
using UniTask.UserIdentity.Application.Ports;
using UniTask.UserIdentity.Domain.Aggregates;
using UniTask.UserIdentity.Domain.Entities;
using UniTask.UserIdentity.Domain.Exceptions;

namespace UniTask.UserIdentity.Application.Tests;

public sealed class AuthServiceTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Check_LoginAsync_ValidCredentials_ShouldReturnTokenPairAndStoreOnlySha256Hash()
    {
        var sut = CreateSut(out _, out var refreshStore, out _, out var user);

        var pair = await sut.LoginAsync(new LoginCommand(user.Email, "Valid_Pass_2026!"));

        Assert.False(string.IsNullOrWhiteSpace(pair.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(pair.RefreshToken));
        Assert.Equal(BaseTime.AddMinutes(15), pair.AccessTokenExpiresAtUtc);

        var expectedHash = ComputeSha256Hex(pair.RefreshToken);
        var stored = Assert.Single(refreshStore.Tokens);
        Assert.Equal(expectedHash, stored.TokenHash);
        Assert.NotEqual(pair.RefreshToken, stored.TokenHash);
        Assert.True(stored.IsActive(BaseTime));
    }

    [Fact]
    public async Task Check_LoginAsync_InvalidPassword_ShouldThrowInvalidCredentialsException()
    {
        var sut = CreateSut(out _, out var refreshStore, out _, out var user);

        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => sut.LoginAsync(new LoginCommand(user.Email, "WrongPassword!")));

        Assert.Empty(refreshStore.Tokens);
    }

    [Fact]
    public async Task Check_RefreshAsync_ActiveToken_ShouldRevokeOldAndIssueNewTokenInSameFamily()
    {
        var sut = CreateSut(out _, out var refreshStore, out var clock, out var user);
        var initialPair = await sut.LoginAsync(new LoginCommand(user.Email, "Valid_Pass_2026!"));
        clock.Advance(TimeSpan.FromMinutes(16));

        var rotatedPair = await sut.RefreshAsync(new RefreshTokenCommand(initialPair.RefreshToken));

        Assert.NotEqual(initialPair.RefreshToken, rotatedPair.RefreshToken);

        var oldToken = await refreshStore.FindByHashAsync(ComputeSha256Hex(initialPair.RefreshToken));
        var newToken = await refreshStore.FindByHashAsync(ComputeSha256Hex(rotatedPair.RefreshToken));

        Assert.NotNull(oldToken);
        Assert.NotNull(newToken);
        Assert.True(oldToken.IsRevoked);
        Assert.True(newToken.IsActive(clock.GetUtcNow()));
        Assert.Equal(oldToken.FamilyId, newToken.FamilyId);
    }

    [Fact]
    public async Task Check_RefreshAsync_ReusedRevokedToken_ShouldRevokeEntireFamilyAndThrowReuseException()
    {
        var sut = CreateSut(out _, out var refreshStore, out var clock, out var user);
        var pair1 = await sut.LoginAsync(new LoginCommand(user.Email, "Valid_Pass_2026!"));
        var pair2 = await sut.RefreshAsync(new RefreshTokenCommand(pair1.RefreshToken));
        clock.Advance(TimeSpan.FromMinutes(5));

        await Assert.ThrowsAsync<RefreshTokenReuseDetectedException>(
            () => sut.RefreshAsync(new RefreshTokenCommand(pair1.RefreshToken)));

        var rt1 = await refreshStore.FindByHashAsync(ComputeSha256Hex(pair1.RefreshToken));
        var rt2 = await refreshStore.FindByHashAsync(ComputeSha256Hex(pair2.RefreshToken));

        Assert.NotNull(rt1);
        Assert.NotNull(rt2);
        Assert.True(rt1.IsRevoked);
        Assert.True(rt2.IsRevoked);
    }

    [Fact]
    public async Task Check_RefreshAsync_ExpiredToken_ShouldThrowInvalidRefreshTokenException()
    {
        var sut = CreateSut(out _, out _, out var clock, out var user);
        var pair = await sut.LoginAsync(new LoginCommand(user.Email, "Valid_Pass_2026!"));
        clock.Advance(TimeSpan.FromDays(8));

        await Assert.ThrowsAsync<InvalidRefreshTokenException>(
            () => sut.RefreshAsync(new RefreshTokenCommand(pair.RefreshToken)));
    }

    private static AuthService CreateSut(
        out FakeUserStore userStore,
        out FakeRefreshTokenStore refreshStore,
        out FakeTimeProvider clock,
        out User user)
    {
        clock = new FakeTimeProvider(BaseTime);
        var hasher = new FakePasswordHasher();
        user = new User(Guid.NewGuid(), "student@unitask.local", hasher.Hash("Valid_Pass_2026!"), ["Customer"]);
        userStore = new FakeUserStore(user);
        refreshStore = new FakeRefreshTokenStore();
        var tokenGenerator = new FakeJwtTokenGenerator(clock);

        return new AuthService(userStore, refreshStore, hasher, tokenGenerator, clock);
    }

    private static string ComputeSha256Hex(string input) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input)));

    private sealed class FakeTimeProvider(DateTimeOffset startUtc) : TimeProvider
    {
        private DateTimeOffset _now = startUtc;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }

    private sealed class FakePasswordHasher : IPasswordHasher
    {
        public string Hash(string password) => $"HASH::{password}";
        public bool Verify(string password, string passwordHash) => passwordHash == Hash(password);
    }

    private sealed class FakeUserStore(User user) : IUserAccountStore
    {
        public Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(string.Equals(email, user.Email, StringComparison.OrdinalIgnoreCase) ? user : null);

        public Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(userId == user.Id ? user : null);
    }

    private sealed class FakeRefreshTokenStore : IRefreshTokenStore
    {
        private readonly List<RefreshToken> _tokens = [];
        public IReadOnlyCollection<RefreshToken> Tokens => _tokens.AsReadOnly();

        public Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken = default)
        {
            _tokens.Add(refreshToken);
            return Task.CompletedTask;
        }

        public Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
            Task.FromResult(_tokens.FirstOrDefault(token => token.TokenHash == tokenHash));

        public Task RevokeFamilyAsync(Guid familyId, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default)
        {
            foreach (var token in _tokens.Where(token => token.FamilyId == familyId))
            {
                token.Revoke(revokedAtUtc);
            }

            return Task.CompletedTask;
        }
    }

    private sealed class FakeJwtTokenGenerator(TimeProvider timeProvider) : IJwtTokenGenerator
    {
        private int _counter;

        public TokenPair GenerateTokenPair(User user)
        {
            var now = timeProvider.GetUtcNow();
            _counter++;
            return new TokenPair(
                $"jwt-access-{_counter}",
                now.AddMinutes(15),
                $"raw-refresh-{_counter}-{Guid.NewGuid()}",
                now.AddDays(7));
        }

        public string HashRefreshToken(string rawRefreshToken) => ComputeSha256Hex(rawRefreshToken);
    }
}
