using UniTask.ApplicationFulfillment.Application.Features.Applications.Queries;

namespace UniTask.ApplicationFulfillment.Application.Ports;

public interface IApplicationReadRepository
{
    Task<IReadOnlyList<ApplicationDto>> GetOpenAsync(CancellationToken cancellationToken = default);
    Task<ApplicationDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
