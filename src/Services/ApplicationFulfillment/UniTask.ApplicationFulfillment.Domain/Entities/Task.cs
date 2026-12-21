using UniTask.ApplicationFulfillment.Domain.Exceptions;

namespace UniTask.ApplicationFulfillment.Domain.Entities;

internal sealed class Task
{
    internal Guid Id { get; private set; }
    internal string Title { get; private set; } = string.Empty;
    internal string Description { get; private set; } = string.Empty;
    internal decimal Price { get; private set; }
    internal TaskStatus Status { get; private set; } = TaskStatus.Pending;

    private Task()
    {
    }

    internal Task(Guid id, string title, string description, decimal price)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Task ID cannot be empty.", nameof(id));
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Task title cannot be empty.", nameof(title));
        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Task description cannot be empty.", nameof(description));
        if (price <= 0)
            throw new ArgumentOutOfRangeException(nameof(price), "Task price must be greater than zero.");

        Id = id;
        Title = title.Trim();
        Description = description.Trim();
        Price = price;
    }

    internal void Complete()
    {
        if (Status == TaskStatus.Completed)
            throw new TaskAlreadyCompletedException(Id);

        Status = TaskStatus.Completed;
    }
}
