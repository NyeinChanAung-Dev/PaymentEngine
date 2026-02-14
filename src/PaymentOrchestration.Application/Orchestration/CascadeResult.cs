using PaymentOrchestration.Application.PspConnectors;
using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Application.Orchestration;

public record CascadeResult(
    bool Success,
    bool IsDeclined,
    PspChargeResponse? Response,
    string? ProcessedByPspId,
    IReadOnlyList<TransactionAttempt> Attempts);
