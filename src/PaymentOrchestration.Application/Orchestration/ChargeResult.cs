using PaymentOrchestration.Domain.Enums;

namespace PaymentOrchestration.Application.Orchestration;

public record ChargeResult(
    Guid TransactionId,
    TransactionStatus Status,
    string? PspIdUsed,
    string? PspTransactionId,
    string? ErrorMessage);
