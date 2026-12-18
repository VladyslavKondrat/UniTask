using UniTask.ApplicationFulfillment.Domain.Entities;
using UniTask.ApplicationFulfillment.Domain.Exceptions;
using UniTask.ApplicationFulfillment.Domain.ValueObjects;
using UniTask.SharedKernel;
using ApplicationTask = UniTask.ApplicationFulfillment.Domain.Entities.Task;
using TaskStatus = UniTask.ApplicationFulfillment.Domain.Entities.TaskStatus;

namespace UniTask.ApplicationFulfillment.Domain.Aggregates;

public interface IPlatformFeePolicy
{
    bool IsApplicable(Application application, StudentTier requesterTier);
    Money CalculateFee(Application application, StudentTier requesterTier);
}

public sealed class Application
{
    private readonly List<ApplicationTask> _tasks = new();
    private readonly List<Payment> _payments = new();

    public enum ApplicationStatus
    {
        Draft,
        Open,
        InProgress,
        Completed,
        Cancelled
    }

    public Guid Id { get; private set; }
    public Guid RequesterId { get; private set; }
    public ApplicationStatus Status { get; private set; } = ApplicationStatus.Draft;
    public Guid? ExecutorId { get; private set; }
    public decimal TotalPrice => _tasks.Sum(task => task.Price);
    public Money? ServiceFeeAmount { get; private set; }
    internal IReadOnlyCollection<ApplicationTask> Tasks => _tasks.AsReadOnly();
    internal IReadOnlyCollection<Payment> Payments => _payments.AsReadOnly();

    private Application()
    {
    }

    public Application(Guid id, Guid requesterId)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Application ID cannot be empty.", nameof(id));
        if (requesterId == Guid.Empty)
            throw new ArgumentException("Requester ID cannot be empty.", nameof(requesterId));

        Id = id;
        RequesterId = requesterId;
    }

    public Guid AddTask(string title, string description, decimal price)
    {
        EnsureDraft();
        var task = new ApplicationTask(Guid.NewGuid(), title, description, price);
        _tasks.Add(task);
        return task.Id;
    }

    public void RemoveTask(Guid taskId)
    {
        EnsureDraft();

        var task = _tasks.SingleOrDefault(item => item.Id == taskId)
            ?? throw new ApplicationTaskNotFoundException(Id, taskId);
        _tasks.Remove(task);
    }

    public void Publish()
    {
        EnsureDraft();
        if (_tasks.Count == 0 || TotalPrice <= 0)
            throw new EmptyApplicationPublishException(Id);

        Status = ApplicationStatus.Open;
    }

    public void AssignExecutor(Guid executorId)
    {
        if (Status != ApplicationStatus.Open)
            throw new ApplicationStateConflictException(Id, Status);
        if (executorId == RequesterId)
            throw new SelfAssignmentNotAllowedException(Id);
        if (executorId == Guid.Empty)
            throw new ArgumentException("Executor ID cannot be empty.", nameof(executorId));

        ExecutorId = executorId;
        Status = ApplicationStatus.InProgress;
    }

    public void CompleteTask(Guid taskId)
    {
        if (Status != ApplicationStatus.InProgress)
            throw new ApplicationStateConflictException(Id, Status);

        var task = _tasks.SingleOrDefault(item => item.Id == taskId)
            ?? throw new ApplicationTaskNotFoundException(Id, taskId);
        task.Complete();
    }

    public void CompleteExecution()
    {
        if (Status != ApplicationStatus.InProgress)
            throw new ApplicationStateConflictException(Id, Status);
        if (_tasks.Any(task => task.Status != TaskStatus.Completed))
            throw new IncompleteTasksInApplicationException(Id);

        Status = ApplicationStatus.Completed;
    }

    public void Cancel(Guid requesterId)
    {
        if (requesterId != RequesterId ||
            Status is not (ApplicationStatus.Draft or ApplicationStatus.Open))
        {
            throw new ApplicationCancellationForbiddenException(Id, Status);
        }

        Status = ApplicationStatus.Cancelled;
    }

    public void EnsureCanBeDeleted()
    {
        if (Status != ApplicationStatus.Draft)
            throw new ApplicationDeletionForbiddenException(Id, Status);
    }

    public void RecordPayment(Guid payerId, string cardNumber)
    {
        if (Status != ApplicationStatus.InProgress)
            throw new InvalidOperationException("Only in-progress applications can be paid.");
        var card = new Card();
        if (!card.ValidateCard(cardNumber))
            throw new ArgumentException("Card number is invalid.", nameof(cardNumber));

        _payments.Add(new Payment(Id, payerId, TotalPrice, card.GetCardType(cardNumber)));
    }

    public void ProcessPayments()
    {
        foreach (var payment in _payments.Where(payment => !payment.IsProcessed))
            payment.MarkAsProcessed();
    }

    private void EnsureDraft()
    {
        if (Status != ApplicationStatus.Draft)
            throw new ApplicationModificationForbiddenException(Id, Status);
    }

    public void ApplyPlatformFee(IPlatformFeePolicy policy, StudentTier requesterTier)
    {
        ArgumentNullException.ThrowIfNull(policy);

        if (Status != ApplicationStatus.Draft)
            throw new ApplicationModificationForbiddenException(Id, Status);

        if (!policy.IsApplicable(this, requesterTier))
            throw new PlatformFeeNotApplicableException(Id);

        var calculatedFee = policy.CalculateFee(this, requesterTier);
        if (calculatedFee is null || calculatedFee.Amount < 0)
            throw new InvalidFeeAmountException(calculatedFee?.Amount ?? -1);

        ServiceFeeAmount = calculatedFee;
    }
}
