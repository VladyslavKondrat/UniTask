using UniTask.ApplicationFulfillment.Application.Features.Applications.Queries;
using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.Domain.Exceptions;

namespace UniTask.ApplicationFulfillment.Application.Features.Applications.Queries.GetApplicationById;

public sealed record GetApplicationByIdQuery(Guid ApplicationId);

public sealed class GetApplicationByIdQueryHandler(IApplicationReadRepository repository)
{
    public async Task<ApplicationDto> HandleAsync(
        GetApplicationByIdQuery query,
        CancellationToken cancellationToken = default)
    {
        return await repository.GetByIdAsync(query.ApplicationId, cancellationToken)
            ?? throw new ApplicationNotFoundException(query.ApplicationId);
    }
}
