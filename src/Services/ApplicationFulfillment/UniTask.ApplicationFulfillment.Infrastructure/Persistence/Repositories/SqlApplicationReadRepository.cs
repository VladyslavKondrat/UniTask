using Microsoft.EntityFrameworkCore;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Queries;
using UniTask.ApplicationFulfillment.Application.Ports;

namespace UniTask.ApplicationFulfillment.Infrastructure.Persistence.Repositories;

internal sealed class SqlApplicationReadRepository(ApplicationFulfillmentDbContext dbContext)
    : IApplicationReadRepository
{
    public async Task<IReadOnlyList<ApplicationDto>> GetOpenAsync(
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Applications
            .AsNoTracking()
            .Where(application =>
                application.Status == Domain.Aggregates.Application.ApplicationStatus.Open)
            .OrderBy(application => application.Id)
            .Select(application => new ApplicationDto(
                application.Id,
                application.Status.ToString(),
                application.Tasks.Sum(task => task.Price),
                application.Tasks
                    .OrderBy(task => task.Id)
                    .Select(task => new ApplicationTaskDto(
                        task.Id,
                        task.Title,
                        task.Description,
                        task.Price,
                        task.Status.ToString()))
                    .ToList()))
            .ToListAsync(cancellationToken);
    }

    public Task<ApplicationDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Applications
            .AsNoTracking()
            .Where(application => application.Id == id)
            .Where(application =>
                application.Status == Domain.Aggregates.Application.ApplicationStatus.Open)
            .Select(application => new ApplicationDto(
                application.Id,
                application.Status.ToString(),
                application.Tasks.Sum(task => task.Price),
                application.Tasks
                    .OrderBy(task => task.Id)
                    .Select(task => new ApplicationTaskDto(
                        task.Id,
                        task.Title,
                        task.Description,
                        task.Price,
                        task.Status.ToString()))
                    .ToList()))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
