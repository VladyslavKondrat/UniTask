using Microsoft.EntityFrameworkCore;
using UniTask.ApplicationFulfillment.Application.Ports;
using ApplicationAggregate = UniTask.ApplicationFulfillment.Domain.Aggregates.Application;

namespace UniTask.ApplicationFulfillment.Infrastructure.Persistence.Repositories;

internal sealed class SqlApplicationRepository(ApplicationFulfillmentDbContext dbContext)
    : IApplicationRepository
{
    public Task<ApplicationAggregate?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Applications
            .Include(application => application.Tasks)
            .Include(application => application.Payments)
            .SingleOrDefaultAsync(application => application.Id == id, cancellationToken);
    }

    public async Task AddAsync(
        ApplicationAggregate application,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Applications.AddAsync(application, cancellationToken);
    }

    public Task DeleteAsync(
        ApplicationAggregate application,
        CancellationToken cancellationToken = default)
    {
        dbContext.Applications.Remove(application);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return dbContext.SaveChangesAsync(cancellationToken);
    }
}
