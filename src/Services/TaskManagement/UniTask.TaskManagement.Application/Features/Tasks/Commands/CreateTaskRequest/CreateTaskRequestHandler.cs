using System;
using System.Threading;
using System.Threading.Tasks;
using UniTask.TaskManagement.Application.Ports;
using DomainTask = UniTask.TaskManagement.Domain.Aggregates.Task;

namespace UniTask.TaskManagement.Application.Features.Tasks.Commands.CreateTaskRequest;

public sealed class CreateTaskRequestHandler(ITaskRepository repository)
{
    public async Task<Guid> HandleAsync(
        CreateTaskRequestCommand command,
        CancellationToken cancellationToken = default)
    {
        var task = new DomainTask(Guid.NewGuid(), command.Title, command.Description, command.Cost);
        await repository.AddAsync(task, cancellationToken);
        return task.Id;
    }
}
