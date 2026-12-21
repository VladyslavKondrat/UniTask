namespace UniTask.ApplicationFulfillment.Domain.Exceptions;

public sealed class ForbiddenAccessException : DomainException
{
    public const string ErrorCode = "security.forbidden_access";

    public ForbiddenAccessException(string message)
        : base(ErrorCode, message)
    {
    }
}
