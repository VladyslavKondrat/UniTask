namespace UniTask.ApplicationFulfillment.Domain.Entities;

internal sealed class Payment
{
    internal Guid Id { get; private set; } = Guid.NewGuid();
    internal Guid ApplicationId { get; private set; }
    internal Guid PayerId { get; private set; }
    internal decimal Amount { get; private set; }
    internal string CardType { get; private set; } = string.Empty;
    internal DateTime RecordedAt { get; private set; } = DateTime.UtcNow;
    internal bool IsProcessed { get; private set; }

    private Payment()
    {
    }

    internal Payment(Guid applicationId, Guid payerId, decimal amount, string cardType)
    {
        if (applicationId == Guid.Empty)
            throw new ArgumentException("Application ID cannot be empty.", nameof(applicationId));
        if (payerId == Guid.Empty)
            throw new ArgumentException("Payer ID cannot be empty.", nameof(payerId));
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment amount must be greater than zero.");
        if (string.IsNullOrWhiteSpace(cardType))
            throw new ArgumentException("Card type cannot be empty.", nameof(cardType));

        ApplicationId = applicationId;
        PayerId = payerId;
        Amount = amount;
        CardType = cardType;
    }

    internal void MarkAsProcessed() => IsProcessed = true;
}
