using UniTask.ApplicationFulfillment.Application.Features.Applications.Queries;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Queries.GetApplicationById;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Queries.GetOpenApplications;
using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.Domain.Exceptions;

namespace UniTask.ApplicationFulfillment.Application.Tests;

public sealed class ApplicationQueryHandlerTests
{
    [Fact]
    public async Task Check_GetApplicationsQueryHandler_ReadRepositoryResult_ShouldReturnIt()
    {
        var expected = new ApplicationDto(
            Guid.NewGuid(),
            "Open",
            50m,
            [new ApplicationTaskDto(Guid.NewGuid(), "Repair", "Repair a phone", 50m, "Pending")]);
        var repository = new InMemoryApplicationReadRepository([expected]);
        var handler = new GetOpenApplicationsQueryHandler(repository);

        var actual = await handler.HandleAsync(new GetOpenApplicationsQuery());

        Assert.Same(expected, Assert.Single(actual));
    }

    [Fact]
    public async Task Check_GetApplicationByIdQueryHandler_MissingApplication_ShouldThrowNotFound()
    {
        var repository = new InMemoryApplicationReadRepository([]);
        var handler = new GetApplicationByIdQueryHandler(repository);
        var applicationId = Guid.NewGuid();

        await Assert.ThrowsAsync<ApplicationNotFoundException>(
            () => handler.HandleAsync(new GetApplicationByIdQuery(applicationId)));
    }

    private sealed class InMemoryApplicationReadRepository(
        IReadOnlyList<ApplicationDto> applications) : IApplicationReadRepository
    {
        public Task<IReadOnlyList<ApplicationDto>> GetOpenAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(applications);
        }

        public Task<ApplicationDto?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(applications.SingleOrDefault(application => application.Id == id));
        }
    }
}
