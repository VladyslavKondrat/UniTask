namespace UniTask.UserIdentity.Domain.Exceptions;

public sealed class InvalidCredentialsException : DomainException
{
    public const string ErrorCode = "security.invalid_credentials";

    public InvalidCredentialsException()
        : base(ErrorCode, "Invalid email or password.")
    {
    }
}

public sealed class InvalidRefreshTokenException : DomainException
{
    public const string ErrorCode = "security.invalid_refresh_token";

    public InvalidRefreshTokenException(string message)
        : base(ErrorCode, message)
    {
    }
}

public sealed class RefreshTokenReuseDetectedException : DomainException
{
    public const string ErrorCode = "security.refresh_token_reused";

    public RefreshTokenReuseDetectedException()
        : base(ErrorCode, "Refresh token reuse detected. All sessions in this token family have been revoked.")
    {
    }
}
