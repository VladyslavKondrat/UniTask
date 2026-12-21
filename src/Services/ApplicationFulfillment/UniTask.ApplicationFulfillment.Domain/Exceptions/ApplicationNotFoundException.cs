namespace UniTask.ApplicationFulfillment.Domain.Exceptions;

public sealed class ApplicationNotFoundException(Guid applicationId)
    : DomainException("application.not_found",
        $"Application '{applicationId}' was not found.");
