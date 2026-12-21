using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.Domain.Exceptions;

namespace UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.CancelApplication;

public sealed record CancelApplicationCommand(Guid ApplicationId);

public sealed class CancelApplicationHandler(
    IApplicationRepository repository,
    ICurrentUserContext currentUser)
{
    public async Task HandleAsync(
        CancelApplicationCommand command,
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
                $"User '{currentUserId}' is not allowed to cancel application '{command.ApplicationId}'.");
        }

        application.Cancel(application.RequesterId);
        await repository.SaveChangesAsync(cancellationToken);
    }
}
