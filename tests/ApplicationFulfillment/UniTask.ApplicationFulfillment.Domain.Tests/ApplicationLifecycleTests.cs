using UniTask.ApplicationFulfillment.Domain.Aggregates;
using UniTask.ApplicationFulfillment.Domain.Entities;
using UniTask.ApplicationFulfillment.Domain.Exceptions;
using DomainTaskStatus = UniTask.ApplicationFulfillment.Domain.Entities.TaskStatus;

namespace UniTask.ApplicationFulfillment.Domain.Tests;

public sealed class ApplicationLifecycleTests
{
    [Fact]
    public void Check_AddTask_NewTaskShouldStartPending()
    {
        var application = CreateApplication();

        var taskId = application.AddTask("Repair", "Repair a phone", 50m);

        var task = Assert.Single(application.Tasks);
        Assert.Equal(taskId, task.Id);
        Assert.Equal(DomainTaskStatus.Pending, task.Status);
    }

    [Fact]
    public void Check_Publish_WithoutTasksShouldThrowEmptyApplicationPublishException()
    {
        var application = CreateApplication();

        var exception = Assert.Throws<EmptyApplicationPublishException>(application.Publish);

        Assert.Equal("application.empty_publish", exception.Code);
    }

    [Fact]
    public void Check_AssignExecutor_RequesterShouldNotBeAssignedToOwnApplication()
    {
        var application = CreateApplication();
        application.AddTask("Repair", "Repair a phone", 50m);
        application.Publish();

        var exception = Assert.Throws<SelfAssignmentNotAllowedException>(
            () => application.AssignExecutor(application.RequesterId));

        Assert.Equal("application.self_assignment_not_allowed", exception.Code);
    }

    [Fact]
    public void Check_RemoveTask_DraftApplicationShouldRemoveSelectedTask()
    {
        var application = CreateApplication();
        var taskId = application.AddTask("Repair", "Repair a phone", 50m);

        application.RemoveTask(taskId);

        Assert.Empty(application.Tasks);
    }

    [Fact]
    public void Check_CompleteExecution_WithPendingTasksShouldThrowIncompleteTasksException()
    {
        var application = CreateInProgressApplication();

        var exception = Assert.Throws<IncompleteTasksInApplicationException>(application.CompleteExecution);

        Assert.Equal("application.incomplete_tasks", exception.Code);
        Assert.Equal(Application.ApplicationStatus.InProgress, application.Status);
    }

    [Fact]
    public void Check_CompleteExecution_WhenAllTasksAreCompletedShouldCompleteApplication()
    {
        var application = CreateInProgressApplication();
        var taskId = Assert.Single(application.Tasks).Id;

        application.CompleteTask(taskId);
        application.CompleteExecution();

        Assert.Equal(Application.ApplicationStatus.Completed, application.Status);
        Assert.Equal(DomainTaskStatus.Completed, Assert.Single(application.Tasks).Status);
    }

    [Fact]
    public void Check_Cancel_DraftApplicationByRequesterShouldCancelApplication()
    {
        var application = CreateApplication();

        application.Cancel(application.RequesterId);

        Assert.Equal(Application.ApplicationStatus.Cancelled, application.Status);
    }

    [Fact]
    public void Check_Cancel_InProgressApplicationShouldRequireMutualAgreement()
    {
        var application = CreateInProgressApplication();

        var exception = Assert.Throws<ApplicationCancellationForbiddenException>(
            () => application.Cancel(application.RequesterId));

        Assert.Equal("application.cancellation_forbidden", exception.Code);
        Assert.Equal(Application.ApplicationStatus.InProgress, application.Status);
    }

    [Fact]
    public void Check_EnsureCanBeDeleted_NonDraftApplicationShouldBeRejected()
    {
        var application = CreateInProgressApplication();

        var exception = Assert.Throws<ApplicationDeletionForbiddenException>(application.EnsureCanBeDeleted);

        Assert.Equal("application.deletion_forbidden", exception.Code);
    }

    private static Application CreateApplication() => new(Guid.NewGuid(), Guid.NewGuid());

    private static Application CreateInProgressApplication()
    {
        var application = CreateApplication();
        application.AddTask("Repair", "Repair a phone", 50m);
        application.Publish();
        application.AssignExecutor(Guid.NewGuid());
        return application;
    }
}
