using PaymentOrchestration.Application.PspConnectors;
using PaymentOrchestration.Domain.Enums;

namespace PaymentOrchestration.Infrastructure.PspConnectors;

/// <summary>
/// A stub PSP connector for testing. Supports configuring predetermined responses
/// for charge, refund, and status operations.
/// </summary>
public class StubPspConnector(string pspId = "stub-psp") : BasePspConnector
{
    public override string PspId { get; } = pspId;

    private PspChargeResponse _nextChargeResponse = new(true, Guid.NewGuid().ToString(), PspResponseCode.Approved, null);
    private PspRefundResponse _nextRefundResponse = new(true, Guid.NewGuid().ToString(), PspResponseCode.Approved, null);
    private PspStatusResponse _nextStatusResponse = new(true, "succeeded", null, null);

    public PspChargeRequest? LastChargeRequest { get; private set; }
    public PspRefundRequest? LastRefundRequest { get; private set; }
    public string? LastStatusTransactionId { get; private set; }

    public void SetNextChargeResponse(PspChargeResponse response) => _nextChargeResponse = response;
    public void SetNextRefundResponse(PspRefundResponse response) => _nextRefundResponse = response;
    public void SetNextStatusResponse(PspStatusResponse response) => _nextStatusResponse = response;

    protected override object TransformChargeRequest(PspChargeRequest request)
    {
        LastChargeRequest = request;
        return request; // Stub passes through as-is
    }

    protected override Task<object> ExecuteCharge(object pspSpecificRequest)
    {
        return Task.FromResult<object>(_nextChargeResponse);
    }

    protected override PspChargeResponse NormalizeChargeResponse(object pspSpecificResponse)
    {
        return (PspChargeResponse)pspSpecificResponse;
    }

    protected override object TransformRefundRequest(PspRefundRequest request)
    {
        LastRefundRequest = request;
        return request; // Stub passes through as-is
    }

    protected override Task<object> ExecuteRefund(object pspSpecificRequest)
    {
        return Task.FromResult<object>(_nextRefundResponse);
    }

    protected override PspRefundResponse NormalizeRefundResponse(object pspSpecificResponse)
    {
        return (PspRefundResponse)pspSpecificResponse;
    }

    public override Task<PspStatusResponse> GetStatus(string pspTransactionId)
    {
        LastStatusTransactionId = pspTransactionId;
        return Task.FromResult(_nextStatusResponse);
    }

    protected override PoeErrorCode MapErrorCode(Exception exception) => exception switch
    {
        TimeoutException => PoeErrorCode.Timeout,
        HttpRequestException => PoeErrorCode.NetworkError,
        _ => PoeErrorCode.ServerError
    };
}