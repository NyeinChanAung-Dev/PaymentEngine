namespace PaymentOrchestration.Application.Orchestration;

public record ChargeCommand(
    Guid MerchantId,
    Guid CustomerId,
    string IdempotencyKey,
    decimal Amount,
    string Currency,
    string PaymentMethodToken,
    string CustomerCountry,
    string PaymentMethodType);
