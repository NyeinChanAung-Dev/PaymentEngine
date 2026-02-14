namespace PaymentOrchestration.Domain.Enums;

public enum TransactionStatus
{
    Pending,
    Routed,
    Succeeded,
    Failed,
    Declined,
    Refunded
}
