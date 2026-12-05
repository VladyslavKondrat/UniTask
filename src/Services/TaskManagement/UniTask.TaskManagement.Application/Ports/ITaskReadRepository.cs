using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UniTask.TaskManagement.Application.Features.Tasks.Queries;

namespace UniTask.TaskManagement.Application.Ports;

public interface ITaskReadRepository
{
    Task<IReadOnlyList<TaskDto>> GetAllAsync(CancellationToken cancellationToken = default);
}
