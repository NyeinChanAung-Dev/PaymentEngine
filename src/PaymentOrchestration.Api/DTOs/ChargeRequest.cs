namespace PaymentOrchestration.Api.DTOs;

public record ChargeRequest(
    decimal Amount,
    string Currency,
    string PaymentMethodToken,
    Guid CustomerId,
    Guid MerchantId,
    string IdempotencyKey,
    string CustomerCountry,
    string PaymentMethodType);
