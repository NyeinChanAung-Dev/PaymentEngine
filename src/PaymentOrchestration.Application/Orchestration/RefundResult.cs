using PaymentOrchestration.Domain.Enums;

namespace PaymentOrchestration.Application.Orchestration;

public record RefundResult(
    Guid RefundId,
    TransactionStatus Status,
    string? ErrorMessage);
