using PaymentOrchestration.Domain.Enums;

namespace PaymentOrchestration.Application.PspConnectors;

public record PspRefundResponse(
    bool Success,
    string? PspRefundId,
    PspResponseCode Code,
    string? ErrorMessage);
