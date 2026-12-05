using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UniTask.TaskManagement.Application.Ports;

namespace UniTask.TaskManagement.Application.Features.Tasks.Queries.ExploreTasks;

public sealed class ExploreTasksQueryHandler(ITaskReadRepository repository)
{
    public Task<IReadOnlyList<TaskDto>> HandleAsync(
        ExploreTasksQuery query,
        CancellationToken cancellationToken = default)
    {
        return repository.GetAllAsync(cancellationToken);
    }
}
