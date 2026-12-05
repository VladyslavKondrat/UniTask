using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using UniTask.TaskManagement.Application.Ports;
using UniTask.TaskManagement.Infrastructure;
using DomainTask = UniTask.TaskManagement.Domain.Aggregates.Task;

namespace UniTask.TaskManagement.Infrastructure.Tests;

public sealed class TaskRepositoryTests
{
    [Fact]
    public async Task Check_TaskRepositories_InMemoryPersistence_ShouldRoundTripAndProjectTask()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:UseInMemoryDatabase"] = "true",
                ["Persistence:InMemoryDatabaseName"] = Guid.NewGuid().ToString()
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddTaskManagementInfrastructure(configuration);

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var writeRepository = scope.ServiceProvider.GetRequiredService<ITaskRepository>();
        var readRepository = scope.ServiceProvider.GetRequiredService<ITaskReadRepository>();
        var task = new DomainTask(Guid.NewGuid(), "Task title", "Task details", 42.50m);

        await writeRepository.AddAsync(task);
        var projectedTask = Assert.Single(await readRepository.GetAllAsync());

        Assert.Equal(task.Id, projectedTask.Id);
        Assert.Equal(task.Title, projectedTask.Title);
        Assert.Equal(task.Description, projectedTask.Description);
        Assert.Equal(42.50m, projectedTask.Cost);
        Assert.Equal("Draft", projectedTask.Status);
    }
}
