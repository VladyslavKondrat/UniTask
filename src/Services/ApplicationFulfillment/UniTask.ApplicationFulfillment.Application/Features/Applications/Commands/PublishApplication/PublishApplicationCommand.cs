using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.Domain.Exceptions;

namespace UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.PublishApplication;

public sealed record PublishApplicationCommand(Guid ApplicationId);

public sealed class PublishApplicationHandler(IApplicationRepository repository)
{
    public async Task HandleAsync(
        PublishApplicationCommand command,
        CancellationToken cancellationToken = default)
    {
        var application = await repository.GetByIdAsync(command.ApplicationId, cancellationToken)
            ?? throw new ApplicationNotFoundException(command.ApplicationId);

        application.Publish();
        await repository.SaveChangesAsync(cancellationToken);
    }
}
