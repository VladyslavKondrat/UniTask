namespace UniTask.ApplicationFulfillment.Application.Exceptions;

public sealed class IdempotencyKeyConflictException : Exception
{
    public const string ErrorCode = "idempotency.key_conflict";

    public IdempotencyKeyConflictException()
        : base("The Idempotency-Key has already been used with different request parameters.")
    {
    }
}
