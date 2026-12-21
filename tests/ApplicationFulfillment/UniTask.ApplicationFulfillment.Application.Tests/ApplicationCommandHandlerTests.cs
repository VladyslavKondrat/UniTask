using UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.AddTaskToApplication;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.CancelApplication;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.CreateApplication;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.DeleteApplication;
using UniTask.ApplicationFulfillment.Application.Features.Applications.Commands.PublishApplication;
using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.Domain.Aggregates;
using UniTask.ApplicationFulfillment.Domain.Exceptions;
using DomainApplication = UniTask.ApplicationFulfillment.Domain.Aggregates.Application;

namespace UniTask.ApplicationFulfillment.Application.Tests;

public sealed class ApplicationCommandHandlerTests
{
    [Fact]
    public async Task Check_CreateApplicationHandler_ValidRequester_ShouldPersistDraft()
    {
        var repository = new InMemoryApplicationRepository();
        var handler = new CreateApplicationHandler(repository);
        var requesterId = Guid.NewGuid();

        var applicationId = await handler.HandleAsync(new CreateApplicationCommand(requesterId));

        var application = Assert.Single(repository.Applications);
        Assert.Equal(applicationId, application.Id);
        Assert.Equal(requesterId, application.RequesterId);
        Assert.Equal(DomainApplication.ApplicationStatus.Draft, application.Status);
        Assert.Equal(1, repository.SaveCount);
    }

    [Fact]
    public async Task Check_AddTaskHandler_ExistingApplication_ShouldPersistTask()
    {
        var application = CreateApplication();
        var repository = new InMemoryApplicationRepository();
        repository.AddExisting(application);
        var handler = new AddTaskToApplicationHandler(repository);

        var taskId = await handler.HandleAsync(
            new AddTaskToApplicationCommand(application.Id, "Repair", "Repair a phone", 50m));

        Assert.NotEqual(Guid.Empty, taskId);
        Assert.Equal(50m, application.TotalPrice);
        Assert.Equal(1, repository.SaveCount);
    }

    [Fact]
    public async Task Check_PublishApplicationHandler_ExistingDraft_ShouldPublishAndSave()
    {
        var application = CreateApplication();
        application.AddTask("Repair", "Repair a phone", 50m);
        var repository = new InMemoryApplicationRepository();
        repository.AddExisting(application);
        var handler = new PublishApplicationHandler(repository);

        await handler.HandleAsync(new PublishApplicationCommand(application.Id));

        Assert.Equal(DomainApplication.ApplicationStatus.Open, application.Status);
        Assert.Equal(1, repository.SaveCount);
    }

    [Fact]
    public async Task Check_CancelApplicationHandler_MissingApplication_ShouldThrowNotFound()
    {
        var repository = new InMemoryApplicationRepository();
        var handler = new CancelApplicationHandler(repository, FakeCurrentUserContext.ForUser(Guid.NewGuid()));

        await Assert.ThrowsAsync<ApplicationNotFoundException>(
            () => handler.HandleAsync(new CancelApplicationCommand(Guid.NewGuid())));
    }

    [Fact]
    public async Task Check_CancelApplicationHandler_WhenCallerIsNotOwnerAndNotAdmin_ShouldThrowForbiddenAccessException()
    {
        var application = CreateApplication();
        var repository = new InMemoryApplicationRepository();
        repository.AddExisting(application);
        var attackerId = Guid.NewGuid();
        var handler = new CancelApplicationHandler(repository, FakeCurrentUserContext.ForUser(attackerId, ["Customer"]));

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => handler.HandleAsync(new CancelApplicationCommand(application.Id)));

        Assert.Equal(DomainApplication.ApplicationStatus.Draft, application.Status);
        Assert.Equal(0, repository.SaveCount);
    }

    [Fact]
    public async Task Check_CancelApplicationHandler_WhenCallerIsOwner_ShouldCancelApplication()
    {
        var application = CreateApplication();
        var repository = new InMemoryApplicationRepository();
        repository.AddExisting(application);
        var handler = new CancelApplicationHandler(repository, FakeCurrentUserContext.ForUser(application.RequesterId, ["Customer"]));

        await handler.HandleAsync(new CancelApplicationCommand(application.Id));

        Assert.Equal(DomainApplication.ApplicationStatus.Cancelled, application.Status);
        Assert.Equal(1, repository.SaveCount);
    }

    [Fact]
    public async Task Check_CancelApplicationHandler_WhenCallerIsAdmin_ShouldCancelApplication()
    {
        var application = CreateApplication();
        var repository = new InMemoryApplicationRepository();
        repository.AddExisting(application);
        var adminId = Guid.NewGuid();
        var handler = new CancelApplicationHandler(repository, FakeCurrentUserContext.ForUser(adminId, ["Admin"]));

        await handler.HandleAsync(new CancelApplicationCommand(application.Id));

        Assert.Equal(DomainApplication.ApplicationStatus.Cancelled, application.Status);
        Assert.Equal(1, repository.SaveCount);
    }

    [Fact]
    public async Task Check_DeleteApplicationHandler_WhenCallerIsNotOwnerAndNotAdmin_ShouldThrowForbiddenAccessException()
    {
        var application = CreateApplication();
        var repository = new InMemoryApplicationRepository();
        repository.AddExisting(application);
        var attackerId = Guid.NewGuid();
        var handler = new DeleteApplicationHandler(repository, FakeCurrentUserContext.ForUser(attackerId, ["Customer"]));

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => handler.HandleAsync(new DeleteApplicationCommand(application.Id)));

        Assert.Single(repository.Applications);
        Assert.Equal(0, repository.SaveCount);
    }

    [Fact]
    public async Task Check_DeleteApplicationHandler_WhenCallerIsAdmin_ShouldDeleteApplication()
    {
        var application = CreateApplication();
        var repository = new InMemoryApplicationRepository();
        repository.AddExisting(application);
        var adminId = Guid.NewGuid();
        var handler = new DeleteApplicationHandler(repository, FakeCurrentUserContext.ForUser(adminId, ["Admin"]));

        await handler.HandleAsync(new DeleteApplicationCommand(application.Id));

        Assert.Empty(repository.Applications);
        Assert.Equal(1, repository.SaveCount);
    }

    [Fact]
    public async Task Check_DeleteApplicationHandler_DraftApplication_ShouldDeleteAndSave()
    {
        var application = CreateApplication();
        var repository = new InMemoryApplicationRepository();
        repository.AddExisting(application);
        var handler = new DeleteApplicationHandler(repository, FakeCurrentUserContext.ForUser(application.RequesterId));

        await handler.HandleAsync(new DeleteApplicationCommand(application.Id));

        Assert.Empty(repository.Applications);
        Assert.Equal(1, repository.SaveCount);
    }

    [Fact]
    public async Task Check_DeleteApplicationHandler_PublishedApplication_ShouldPreserveApplication()
    {
        var application = CreateApplication();
        application.AddTask("Repair", "Repair a phone", 50m);
        application.Publish();
        var repository = new InMemoryApplicationRepository();
        repository.AddExisting(application);
        var handler = new DeleteApplicationHandler(repository, FakeCurrentUserContext.ForUser(application.RequesterId));

        await Assert.ThrowsAsync<ApplicationDeletionForbiddenException>(
            () => handler.HandleAsync(new DeleteApplicationCommand(application.Id)));

        Assert.Single(repository.Applications);
        Assert.Equal(0, repository.SaveCount);
    }

    private static DomainApplication CreateApplication() => new(Guid.NewGuid(), Guid.NewGuid());

    private sealed class FakeCurrentUserContext : ICurrentUserContext
    {
        private readonly HashSet<string> _roles;
        private readonly HashSet<string> _scopes;

        private FakeCurrentUserContext(Guid userId, IEnumerable<string>? roles = null, IEnumerable<string>? scopes = null)
        {
            UserId = userId;
            _roles = new HashSet<string>(roles ?? ["Customer"], StringComparer.Ordinal);
            _scopes = new HashSet<string>(scopes ?? [], StringComparer.Ordinal);
        }

        public bool IsAuthenticated => UserId.HasValue;
        public Guid? UserId { get; }
        public string? Email => "test@unitask.local";

        public Guid GetRequiredUserId() =>
            UserId ?? throw new UnauthorizedAccessException("Missing user ID.");

        public bool IsInRole(string role) => _roles.Contains(role);

        public bool HasScope(string scope) => _scopes.Contains(scope);

        public static FakeCurrentUserContext ForUser(
            Guid userId,
            IEnumerable<string>? roles = null,
            IEnumerable<string>? scopes = null) =>
            new(userId, roles, scopes);
    }

    private sealed class InMemoryApplicationRepository : IApplicationRepository
    {
        private readonly Dictionary<Guid, DomainApplication> _applications = new();

        public IReadOnlyCollection<DomainApplication> Applications => _applications.Values;
        public int SaveCount { get; private set; }

        public void AddExisting(DomainApplication application) => _applications.Add(application.Id, application);

        public Task<DomainApplication?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default)
        {
            _applications.TryGetValue(id, out var application);
            return Task.FromResult(application);
        }

        public Task AddAsync(DomainApplication application, CancellationToken cancellationToken = default)
        {
            _applications.Add(application.Id, application);
            return Task.CompletedTask;
        }

        public Task DeleteAsync(DomainApplication application, CancellationToken cancellationToken = default)
        {
            _applications.Remove(application.Id);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.CompletedTask;
        }
    }
}
