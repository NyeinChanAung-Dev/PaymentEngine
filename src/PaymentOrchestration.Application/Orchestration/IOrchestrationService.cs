using PaymentOrchestration.Domain.Enums;

namespace PaymentOrchestration.Application.Orchestration;

public interface IOrchestrationService
{
    Task<ChargeResult> ProcessCharge(ChargeCommand command);
    Task<RefundResult> ProcessRefund(RefundCommand command);
    Task<TransactionStatus> GetTransactionStatus(Guid transactionId);
}
