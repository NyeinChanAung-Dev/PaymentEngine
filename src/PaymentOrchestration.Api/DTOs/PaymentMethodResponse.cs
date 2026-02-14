namespace PaymentOrchestration.Api.DTOs;

public record PaymentMethodResponse(
    Guid Id,
    string Token,
    string LastFourDigits,
    string CardBrand,
    string ExpiryMonth,
    string ExpiryYear);
