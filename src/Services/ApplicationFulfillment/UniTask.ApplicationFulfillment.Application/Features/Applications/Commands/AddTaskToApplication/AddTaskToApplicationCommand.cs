using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.Domain.Exceptions;

namespace UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.AddTaskToApplication;

public sealed record AddTaskToApplicationCommand(
    Guid ApplicationId,
    string Title,
    string Description,
    decimal Price);

public sealed class AddTaskToApplicationHandler(IApplicationRepository repository)
{
    public async Task<Guid> HandleAsync(
        AddTaskToApplicationCommand command,
        CancellationToken cancellationToken = default)
    {
        var application = await repository.GetByIdAsync(command.ApplicationId, cancellationToken)
            ?? throw new ApplicationNotFoundException(command.ApplicationId);

        var taskId = application.AddTask(command.Title, command.Description, command.Price);
        await repository.SaveChangesAsync(cancellationToken);
        return taskId;
    }
}
