using PaymentOrchestration.Domain.Enums;

namespace PaymentOrchestration.Application.PspConnectors;

public record PspChargeResponse(
    bool Success,
    string? PspTransactionId,
    PspResponseCode Code,
    string? ErrorMessage);
