using ApplicationAggregate = UniTask.ApplicationFulfillment.Domain.Aggregates.Application;

namespace UniTask.ApplicationFulfillment.Application.Ports;

public interface IApplicationRepository
{
    Task<ApplicationAggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(ApplicationAggregate application, CancellationToken cancellationToken = default);
    Task DeleteAsync(ApplicationAggregate application, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
