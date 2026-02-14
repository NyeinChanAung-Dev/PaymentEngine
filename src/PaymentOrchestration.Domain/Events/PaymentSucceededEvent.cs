namespace PaymentOrchestration.Domain.Events;

/// <summary>
/// Raised when a payment transaction succeeds at a PSP.
/// </summary>
public record PaymentSucceededEvent(Guid TransactionId, string PspId, string PspTransactionId)
    : DomainEvent(Guid.NewGuid(), DateTime.UtcNow, "payment.succeeded");
