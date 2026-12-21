using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.Domain.Exceptions;

namespace UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.CompleteTask;

public sealed record CompleteTaskCommand(Guid ApplicationId, Guid TaskId);

public sealed class CompleteTaskHandler(IApplicationRepository repository)
{
    public async Task HandleAsync(
        CompleteTaskCommand command,
        CancellationToken cancellationToken = default)
    {
        var application = await repository.GetByIdAsync(command.ApplicationId, cancellationToken)
            ?? throw new ApplicationNotFoundException(command.ApplicationId);

        application.CompleteTask(command.TaskId);
        await repository.SaveChangesAsync(cancellationToken);
    }
}
