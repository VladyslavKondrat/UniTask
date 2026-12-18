using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.Domain.Exceptions;

namespace UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.CancelApplication;

public sealed record CancelApplicationCommand(Guid ApplicationId, Guid RequesterId);

public sealed class CancelApplicationHandler(IApplicationRepository repository)
{
    public async Task HandleAsync(
        CancelApplicationCommand command,
        CancellationToken cancellationToken = default)
    {
        var application = await repository.GetByIdAsync(command.ApplicationId, cancellationToken)
            ?? throw new ApplicationNotFoundException(command.ApplicationId);

        application.Cancel(command.RequesterId);
        await repository.SaveChangesAsync(cancellationToken);
    }
}
