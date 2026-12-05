using System.Threading;
using System.Threading.Tasks;
using TaskManagement.Domain.Exceptions;
using UniTask.TaskManagement.Application.Ports;

namespace UniTask.TaskManagement.Application.Features.Tasks.Commands.PublishTask;

public sealed class PublishTaskHandler(ITaskRepository repository)
{
    public async Task HandleAsync(
        PublishTaskCommand command,
        CancellationToken cancellationToken = default)
    {
        var task = await repository.GetByIdAsync(command.TaskId, cancellationToken)
            ?? throw new TaskNotFoundException(command.TaskId);

        task.PublishTask();
        await repository.UpdateAsync(task, cancellationToken);
    }
}
