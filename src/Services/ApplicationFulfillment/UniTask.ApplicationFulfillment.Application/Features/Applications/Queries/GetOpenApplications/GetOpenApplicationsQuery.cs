using UniTask.ApplicationFulfillment.Application.Features.Applications.Queries;
using UniTask.ApplicationFulfillment.Application.Ports;

namespace UniTask.ApplicationFulfillment.Application.Features.Applications.Queries.GetOpenApplications;

public sealed record GetOpenApplicationsQuery;

public sealed class GetOpenApplicationsQueryHandler(IApplicationReadRepository repository)
{
    public Task<IReadOnlyList<ApplicationDto>> HandleAsync(
        GetOpenApplicationsQuery query,
        CancellationToken cancellationToken = default)
    {
        return repository.GetOpenAsync(cancellationToken);
    }
}
