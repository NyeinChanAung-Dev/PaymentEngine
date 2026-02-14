namespace PaymentOrchestration.Domain.Events;

/// <summary>
/// Raised when a payment transaction is initiated.
/// </summary>
public record PaymentInitiatedEvent(Guid TransactionId, decimal Amount, string Currency)
    : DomainEvent(Guid.NewGuid(), DateTime.UtcNow, "payment.initiated");
