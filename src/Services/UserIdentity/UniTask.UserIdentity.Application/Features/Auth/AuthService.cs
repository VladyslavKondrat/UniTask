using UniTask.UserIdentity.Application.Ports;
using UniTask.UserIdentity.Domain.Entities;
using UniTask.UserIdentity.Domain.Exceptions;

namespace UniTask.UserIdentity.Application.Features.Auth;

public sealed record LoginCommand(string Email, string Password);
public sealed record RefreshTokenCommand(string RefreshToken);

public sealed class AuthService(
    IUserAccountStore userAccountStore,
    IRefreshTokenStore refreshTokenStore,
    IPasswordHasher passwordHasher,
    IJwtTokenGenerator jwtTokenGenerator,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<TokenPair> LoginAsync(
        LoginCommand command,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.Email) || string.IsNullOrWhiteSpace(command.Password))
        {
            throw new InvalidCredentialsException();
        }

        var normalizedEmail = command.Email.Trim().ToLowerInvariant();
        var user = await userAccountStore.FindByEmailAsync(normalizedEmail, cancellationToken);

        if (user is null || !passwordHasher.Verify(command.Password, user.PasswordHash))
        {
            throw new InvalidCredentialsException();
        }

        var tokenPair = jwtTokenGenerator.GenerateTokenPair(user);
        var refreshTokenHash = jwtTokenGenerator.HashRefreshToken(tokenPair.RefreshToken);
        var storedToken = new RefreshToken(
            id: Guid.NewGuid(),
            userId: user.Id,
            familyId: Guid.NewGuid(),
            tokenHash: refreshTokenHash,
            expiresAtUtc: tokenPair.RefreshTokenExpiresAtUtc);

        await refreshTokenStore.AddAsync(storedToken, cancellationToken);
        return tokenPair;
    }

    public async Task<TokenPair> RefreshAsync(
        RefreshTokenCommand command,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            throw new InvalidRefreshTokenException("Refresh token is required.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var presentedHash = jwtTokenGenerator.HashRefreshToken(command.RefreshToken);
        var existingToken = await refreshTokenStore.FindByHashAsync(presentedHash, cancellationToken)
            ?? throw new InvalidRefreshTokenException("Refresh token was not found.");

        if (existingToken.IsRevoked)
        {
            await refreshTokenStore.RevokeFamilyAsync(existingToken.FamilyId, nowUtc, cancellationToken);
            throw new RefreshTokenReuseDetectedException();
        }

        if (!existingToken.IsActive(nowUtc))
        {
            existingToken.Revoke(nowUtc);
            throw new InvalidRefreshTokenException("Refresh token has expired.");
        }

        var user = await userAccountStore.FindByIdAsync(existingToken.UserId, cancellationToken)
            ?? throw new InvalidRefreshTokenException("User account no longer exists.");

        existingToken.Revoke(nowUtc);

        var newTokenPair = jwtTokenGenerator.GenerateTokenPair(user);
        var newHash = jwtTokenGenerator.HashRefreshToken(newTokenPair.RefreshToken);
        var replacementToken = new RefreshToken(
            id: Guid.NewGuid(),
            userId: user.Id,
            familyId: existingToken.FamilyId,
            tokenHash: newHash,
            expiresAtUtc: newTokenPair.RefreshTokenExpiresAtUtc);

        await refreshTokenStore.AddAsync(replacementToken, cancellationToken);
        return newTokenPair;
    }
}
