using UniTask.TaskManagement.Domain.Exceptions;
using UniTask.SharedKernel;

namespace UniTask.TaskManagement.Domain.ValueObjects;

public sealed class TaskCost : IEquatable<TaskCost>
{
    private const decimal MinCost = 0.01m;
    private const decimal MaxCost = 100000m;
    private Money _money = new(MinCost);

    public decimal Amount
    {
        get => _money.Amount;
        private set => _money = new Money(value);
    }

    private TaskCost()
    {
    }

    public TaskCost(decimal amount)
    {
        if (amount < MinCost || amount > MaxCost)
        {
            throw new InvalidCostException(amount);
        }

        _money = new Money(amount);
    }

    public bool Equals(TaskCost? other) => other is not null && Amount == other.Amount;
    public override bool Equals(object? obj) => obj is TaskCost other && Equals(other);
    public override int GetHashCode() => Amount.GetHashCode();
    public override string ToString() => Amount.ToString("F2");
    public static implicit operator decimal(TaskCost taskCost) => taskCost.Amount;
}