namespace PaymentOrchestration.Application.PspConnectors;

public interface IPspConnector
{
    string PspId { get; }
    Task<PspChargeResponse> Charge(PspChargeRequest request);
    Task<PspRefundResponse> Refund(PspRefundRequest request);
    Task<PspStatusResponse> GetStatus(string pspTransactionId);
}
