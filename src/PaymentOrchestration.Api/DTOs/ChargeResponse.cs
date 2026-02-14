namespace PaymentOrchestration.Api.DTOs;

public record ChargeResponse(
    Guid TransactionId,
    string Status,
    string? PspIdUsed,
    string? PspTransactionId,
    string? ErrorMessage);
