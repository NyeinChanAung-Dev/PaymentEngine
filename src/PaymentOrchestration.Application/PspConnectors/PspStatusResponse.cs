namespace PaymentOrchestration.Application.PspConnectors;

public record PspStatusResponse(
    bool Found,
    string? Status,
    string? PspTransactionId,
    string? ErrorMessage);
