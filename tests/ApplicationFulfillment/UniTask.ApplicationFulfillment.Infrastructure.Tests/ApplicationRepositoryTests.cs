using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Queries;
using UniTask.ApplicationFulfillment.Domain.Aggregates;
using UniTask.ApplicationFulfillment.Infrastructure;
using UniTask.ApplicationFulfillment.Domain.ValueObjects;
using UniTask.SharedKernel;
using DomainApplication = UniTask.ApplicationFulfillment.Domain.Aggregates.Application;

namespace UniTask.ApplicationFulfillment.Infrastructure.Tests;

public sealed class ApplicationRepositoryTests
{
    [Fact]
    public async Task Check_ApplicationRepository_FullAggregateGraph_ShouldRoundTripAndTrackChanges()
    {
        var databaseName = Guid.NewGuid().ToString();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:UseInMemoryDatabase"] = "true",
                ["Persistence:InMemoryDatabaseName"] = databaseName
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationFulfillmentInfrastructure(configuration);

        await using var provider = services.BuildServiceProvider();
        var application = new DomainApplication(Guid.NewGuid(), Guid.NewGuid());
        var taskId = application.AddTask("Repair", "Repair a phone", 42.50m);
        application.ApplyPlatformFee(new TestPlatformFeePolicy(), StudentTier.Standard);
        application.Publish();
        application.AssignExecutor(Guid.NewGuid());

        await using (var scope = provider.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IApplicationRepository>();
            await repository.AddAsync(application);
            await repository.SaveChangesAsync();
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IApplicationRepository>();
            var loadedApplication = await repository.GetByIdAsync(application.Id);

            Assert.NotNull(loadedApplication);
            Assert.Equal(42.50m, loadedApplication.TotalPrice);
            Assert.Equal(DomainApplication.ApplicationStatus.InProgress, loadedApplication.Status);
            Assert.Equal(new Money(5m), loadedApplication.ServiceFeeAmount);

            loadedApplication.CompleteTask(taskId);
            loadedApplication.CompleteExecution();
            await repository.SaveChangesAsync();
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IApplicationRepository>();
            var completedApplication = await repository.GetByIdAsync(application.Id);

            Assert.NotNull(completedApplication);
            Assert.Equal(DomainApplication.ApplicationStatus.Completed, completedApplication.Status);
            Assert.Equal(42.50m, completedApplication.TotalPrice);

            var readRepository = scope.ServiceProvider.GetRequiredService<IApplicationReadRepository>();
            Assert.Null(await readRepository.GetByIdAsync(application.Id));
            Assert.Empty(await readRepository.GetOpenAsync());
        }
    }

    private sealed class TestPlatformFeePolicy : IPlatformFeePolicy
    {
        public bool IsApplicable(DomainApplication application, StudentTier requesterTier) => true;

        public Money CalculateFee(DomainApplication application, StudentTier requesterTier) => new(5m);
    }
}
