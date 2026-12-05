using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using UniTask.TaskManagement.Application.Features.Tasks.Queries;
using UniTask.TaskManagement.Application.Ports;

namespace UniTask.TaskManagement.Infrastructure.Persistence.Repositories;

internal sealed class SqlTaskReadRepository(TaskManagementDbContext dbContext) : ITaskReadRepository
{
    public async Task<IReadOnlyList<TaskDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.Tasks
            .AsNoTracking()
            .Select(task => new TaskDto(
                task.Id,
                task.Title,
                task.Description,
                task.Cost.Amount,
                task.Status.ToString(),
                task.AssignedExecutorId,
                task.CreatedAt,
                task.PublishedAt,
                task.AssignedAt,
                task.TimeSubmitted))
            .ToListAsync(cancellationToken);
    }
}
