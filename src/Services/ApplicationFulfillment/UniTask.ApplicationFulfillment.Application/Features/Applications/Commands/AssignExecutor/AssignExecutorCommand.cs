using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.Domain.Exceptions;

namespace UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.AssignExecutor;

public sealed record AssignExecutorCommand(Guid ApplicationId, Guid ExecutorId);

public sealed class AssignExecutorHandler(IApplicationRepository repository)
{
    public async Task HandleAsync(
        AssignExecutorCommand command,
        CancellationToken cancellationToken = default)
    {
        var application = await repository.GetByIdAsync(command.ApplicationId, cancellationToken)
            ?? throw new ApplicationNotFoundException(command.ApplicationId);

        application.AssignExecutor(command.ExecutorId);
        await repository.SaveChangesAsync(cancellationToken);
    }
}
