namespace PaymentOrchestration.Api.DTOs;

public record TransactionStatusResponse(
    Guid TransactionId,
    string Status);
