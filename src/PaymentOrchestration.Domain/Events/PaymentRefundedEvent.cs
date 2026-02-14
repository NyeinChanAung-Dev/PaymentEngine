namespace PaymentOrchestration.Domain.Events;

/// <summary>
/// Raised when a payment transaction is refunded.
/// </summary>
public record PaymentRefundedEvent(Guid TransactionId, Guid RefundTransactionId, decimal Amount)
    : DomainEvent(Guid.NewGuid(), DateTime.UtcNow, "payment.refunded");
