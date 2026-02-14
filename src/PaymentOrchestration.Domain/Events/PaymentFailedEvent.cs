namespace PaymentOrchestration.Domain.Events;

/// <summary>
/// Raised when a payment transaction fails.
/// </summary>
public record PaymentFailedEvent(Guid TransactionId, string Reason)
    : DomainEvent(Guid.NewGuid(), DateTime.UtcNow, "payment.failed");
