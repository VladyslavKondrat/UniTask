using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.Domain.Exceptions;

namespace UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.DeleteApplication;

public sealed record DeleteApplicationCommand(Guid ApplicationId);

public sealed class DeleteApplicationHandler(
    IApplicationRepository repository,
    ICurrentUserContext currentUser)
{
    public async Task HandleAsync(
        DeleteApplicationCommand command,
        CancellationToken cancellationToken = default)
    {
        var application = await repository.GetByIdAsync(command.ApplicationId, cancellationToken)
            ?? throw new ApplicationNotFoundException(command.ApplicationId);

        var currentUserId = currentUser.GetRequiredUserId();
        var isOwner = application.RequesterId == currentUserId;
        var isAdmin = currentUser.IsInRole("Admin");

        if (!isOwner && !isAdmin)
        {
            throw new ForbiddenAccessException(
                $"User '{currentUserId}' is not allowed to delete application '{command.ApplicationId}'.");
        }

        application.EnsureCanBeDeleted();
        await repository.DeleteAsync(application, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
    }
}
