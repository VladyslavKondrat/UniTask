using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.Domain.Exceptions;

namespace UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.CompleteApplicationExecution;

public sealed record CompleteApplicationExecutionCommand(Guid ApplicationId);

public sealed class CompleteApplicationExecutionHandler(IApplicationRepository repository)
{
    public async Task HandleAsync(
        CompleteApplicationExecutionCommand command,
        CancellationToken cancellationToken = default)
    {
        var application = await repository.GetByIdAsync(command.ApplicationId, cancellationToken)
            ?? throw new ApplicationNotFoundException(command.ApplicationId);

        application.CompleteExecution();
        await repository.SaveChangesAsync(cancellationToken);
    }
}
