using UniTask.ApplicationFulfillment.Application.Ports;
using ApplicationAggregate = UniTask.ApplicationFulfillment.Domain.Aggregates.Application;

namespace UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.CreateApplication;

public sealed record CreateApplicationCommand(Guid RequesterId);

public sealed class CreateApplicationHandler(IApplicationRepository repository)
{
    public async Task<Guid> HandleAsync(
        CreateApplicationCommand command,
        CancellationToken cancellationToken = default)
    {
        var application = new ApplicationAggregate(Guid.NewGuid(), command.RequesterId);
        await repository.AddAsync(application, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return application.Id;
    }
}
