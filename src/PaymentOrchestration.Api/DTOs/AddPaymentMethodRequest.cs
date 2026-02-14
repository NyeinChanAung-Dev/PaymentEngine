namespace PaymentOrchestration.Api.DTOs;

public record AddPaymentMethodRequest(
    string CardNumber,
    string CardBrand,
    string ExpiryMonth,
    string ExpiryYear);
