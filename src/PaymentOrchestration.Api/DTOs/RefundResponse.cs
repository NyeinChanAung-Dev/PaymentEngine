namespace PaymentOrchestration.Api.DTOs;

public record RefundResponse(
    Guid RefundId,
    string Status,
    string? ErrorMessage);
