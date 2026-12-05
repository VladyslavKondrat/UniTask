using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TaskManagement.Domain.Exceptions;
using UniTask.TaskManagement.Application.Features.Tasks.Commands.CreateTaskRequest;
using UniTask.TaskManagement.Application.Features.Tasks.Commands.PublishTask;
using UniTask.TaskManagement.Application.Features.Tasks.Queries.ExploreTasks;
using UniTask.TaskManagement.Application.Features.Tasks.Queries;
using UniTask.TaskManagement.Application.Ports;
using DomainTask = UniTask.TaskManagement.Domain.Aggregates.Task;

namespace UniTask.TaskManagement.Application.Tests;

public sealed class TaskFeatureHandlerTests
{
    [Fact]
    public async Task Check_CreateTaskRequestHandler_ValidRequest_ShouldPersistTask()
    {
        var repository = new InMemoryTaskRepository();
        var handler = new CreateTaskRequestHandler(repository);
        var command = new CreateTaskRequestCommand("Title", "Description", 25m);

        var taskId = await handler.HandleAsync(command);

        var persistedTask = Assert.Single(repository.Tasks);
        Assert.Equal(taskId, persistedTask.Id);
        Assert.Equal(DomainTask.TaskStatus.Draft, persistedTask.Status);
    }

    [Fact]
    public async Task Check_PublishTaskHandler_ExistingDraft_ShouldPublishTask()
    {
        var task = new DomainTask(Guid.NewGuid(), "Title", "Description", 25m);
        var repository = new InMemoryTaskRepository();
        repository.Tasks.Add(task);
        var handler = new PublishTaskHandler(repository);

        await handler.HandleAsync(new PublishTaskCommand(task.Id));

        Assert.Equal(DomainTask.TaskStatus.Published, task.Status);
        Assert.Equal(task.Id, repository.UpdatedTaskId);
    }

    [Fact]
    public async Task Check_PublishTaskHandler_MissingTask_ShouldThrowTaskNotFoundException()
    {
        var repository = new InMemoryTaskRepository();
        var handler = new PublishTaskHandler(repository);

        await Assert.ThrowsAsync<TaskNotFoundException>(
            () => handler.HandleAsync(new PublishTaskCommand(Guid.NewGuid())));
    }

    [Fact]
    public async Task Check_ExploreTasksQueryHandler_ReadRepositoryResult_ShouldReturnIt()
    {
        var expected = new TaskDto(
            Guid.NewGuid(), "Title", "Description", 25m, "Draft", null,
            DateTime.UtcNow, null, null, null);
        var readRepository = new InMemoryTaskReadRepository([expected]);
        var handler = new ExploreTasksQueryHandler(readRepository);

        var actual = await handler.HandleAsync(new ExploreTasksQuery());

        Assert.Same(expected, Assert.Single(actual));
    }

    private sealed class InMemoryTaskRepository : ITaskRepository
    {
        public List<DomainTask> Tasks { get; } = [];
        public Guid? UpdatedTaskId { get; private set; }

        public Task<DomainTask?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Tasks.SingleOrDefault(task => task.Id == id));
        }

        public Task AddAsync(DomainTask task, CancellationToken cancellationToken = default)
        {
            Tasks.Add(task);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(DomainTask task, CancellationToken cancellationToken = default)
        {
            UpdatedTaskId = task.Id;
            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryTaskReadRepository(IReadOnlyList<TaskDto> tasks) : ITaskReadRepository
    {
        public Task<IReadOnlyList<TaskDto>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(tasks);
        }
    }
}
