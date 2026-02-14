namespace PaymentOrchestration.Application.Orchestration;

public record RefundCommand(
    Guid TransactionId,
    decimal Amount);
