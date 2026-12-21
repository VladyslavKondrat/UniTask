using UniTask.ApplicationFulfillment.Domain.Aggregates;

namespace UniTask.ApplicationFulfillment.Domain.Exceptions;

public sealed class EmptyApplicationPublishException(Guid applicationId)
    : DomainException("application.empty_publish",
        $"Application '{applicationId}' must contain tasks with a positive total price before publishing.");

public sealed class SelfAssignmentNotAllowedException(Guid applicationId)
    : DomainException("application.self_assignment_not_allowed",
        $"Requester cannot be assigned as executor for application '{applicationId}'.");

public sealed class IncompleteTasksInApplicationException(Guid applicationId)
    : DomainException("application.incomplete_tasks",
        $"Application '{applicationId}' cannot be completed while tasks remain incomplete.");

public sealed class ApplicationStateConflictException(
    Guid applicationId,
    Application.ApplicationStatus status)
    : DomainException("application.state_conflict",
        $"Operation is not allowed for application '{applicationId}' in '{status}' status.");

public sealed class ApplicationTaskNotFoundException(Guid applicationId, Guid taskId)
    : DomainException("application.task_not_found",
        $"Task '{taskId}' does not exist in application '{applicationId}'.");

public sealed class TaskAlreadyCompletedException(Guid taskId)
    : DomainException("application.task_already_completed",
        $"Task '{taskId}' has already been completed.");

public sealed class ApplicationCancellationForbiddenException(
    Guid applicationId,
    Application.ApplicationStatus status)
    : DomainException("application.cancellation_forbidden",
        $"Application '{applicationId}' cannot be cancelled by the requester in '{status}' status.");

public sealed class ApplicationDeletionForbiddenException(
    Guid applicationId,
    Application.ApplicationStatus status)
    : DomainException("application.deletion_forbidden",
        $"Application '{applicationId}' cannot be deleted in '{status}' status.");
