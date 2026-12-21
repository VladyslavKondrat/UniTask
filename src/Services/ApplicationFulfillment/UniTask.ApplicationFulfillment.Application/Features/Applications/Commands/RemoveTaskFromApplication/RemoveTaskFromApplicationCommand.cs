using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.Domain.Exceptions;

namespace UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.RemoveTaskFromApplication;

public sealed record RemoveTaskFromApplicationCommand(Guid ApplicationId, Guid TaskId);

public sealed class RemoveTaskFromApplicationHandler(IApplicationRepository repository)
{
    public async Task HandleAsync(
        RemoveTaskFromApplicationCommand command,
        CancellationToken cancellationToken = default)
    {
        var application = await repository.GetByIdAsync(command.ApplicationId, cancellationToken)
            ?? throw new ApplicationNotFoundException(command.ApplicationId);

        application.RemoveTask(command.TaskId);
        await repository.SaveChangesAsync(cancellationToken);
    }
}
