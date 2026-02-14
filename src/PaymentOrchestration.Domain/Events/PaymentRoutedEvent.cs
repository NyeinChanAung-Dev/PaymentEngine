namespace PaymentOrchestration.Domain.Events;

/// <summary>
/// Raised when a payment transaction is routed to a PSP.
/// </summary>
public record PaymentRoutedEvent(Guid TransactionId, string PspId)
    : DomainEvent(Guid.NewGuid(), DateTime.UtcNow, "payment.routed");
