using PaymentOrchestration.Application.PspConnectors;
using PaymentOrchestration.Domain.Enums;

namespace PaymentOrchestration.Infrastructure.PspConnectors;

/// <summary>
/// Abstract base class for PSP connectors implementing the template method pattern.
/// Concrete connectors override transformation and normalization methods
/// to handle PSP-specific formats. PSP calls are routed through a circuit breaker
/// when one is configured.
/// </summary>
public abstract class BasePspConnector : IPspConnector
{
    private CircuitBreakerStateProvider? _circuitBreaker;

    public abstract string PspId { get; }

    /// <summary>
    /// Sets the circuit breaker state provider for this connector.
    /// When set, all charge and refund calls are routed through the circuit breaker.
    /// </summary>
    public void SetCircuitBreaker(CircuitBreakerStateProvider circuitBreaker)
    {
        _circuitBreaker = circuitBreaker;
    }

    public async Task<PspChargeResponse> Charge(PspChargeRequest request)
    {
        if (_circuitBreaker is not null)
        {
            return await _circuitBreaker.ExecuteCharge(PspId, () => ExecuteChargeInternal(request));
        }

        return await ExecuteChargeInternal(request);
    }

    public async Task<PspRefundResponse> Refund(PspRefundRequest request)
    {
        if (_circuitBreaker is not null)
        {
            return await _circuitBreaker.ExecuteRefund(PspId, () => ExecuteRefundInternal(request));
        }

        return await ExecuteRefundInternal(request);
    }

    private async Task<PspChargeResponse> ExecuteChargeInternal(PspChargeRequest request)
    {
        try
        {
            var pspRequest = TransformChargeRequest(request);
            var pspResponse = await ExecuteCharge(pspRequest);
            return NormalizeChargeResponse(pspResponse);
        }
        catch (Exception ex)
        {
            var errorCode = MapErrorCode(ex);
            return new PspChargeResponse(false, null, MapPoeErrorToPspResponseCode(errorCode), ex.Message);
        }
    }

    private async Task<PspRefundResponse> ExecuteRefundInternal(PspRefundRequest request)
    {
        try
        {
            var pspRequest = TransformRefundRequest(request);
            var pspResponse = await ExecuteRefund(pspRequest);
            return NormalizeRefundResponse(pspResponse);
        }
        catch (Exception ex)
        {
            var errorCode = MapErrorCode(ex);
            return new PspRefundResponse(false, null, MapPoeErrorToPspResponseCode(errorCode), ex.Message);
        }
    }

    public abstract Task<PspStatusResponse> GetStatus(string pspTransactionId);

    /// <summary>
    /// Transforms a POE standard charge request into a PSP-specific format.
    /// </summary>
    protected abstract object TransformChargeRequest(PspChargeRequest request);

    /// <summary>
    /// Executes the charge against the PSP using the transformed request.
    /// </summary>
    protected abstract Task<object> ExecuteCharge(object pspSpecificRequest);

    /// <summary>
    /// Normalizes a PSP-specific charge response back to the POE standard format.
    /// </summary>
    protected abstract PspChargeResponse NormalizeChargeResponse(object pspSpecificResponse);

    /// <summary>
    /// Transforms a POE standard refund request into a PSP-specific format.
    /// </summary>
    protected abstract object TransformRefundRequest(PspRefundRequest request);

    /// <summary>
    /// Executes the refund against the PSP using the transformed request.
    /// </summary>
    protected abstract Task<object> ExecuteRefund(object pspSpecificRequest);

    /// <summary>
    /// Normalizes a PSP-specific refund response back to the POE standard format.
    /// </summary>
    protected abstract PspRefundResponse NormalizeRefundResponse(object pspSpecificResponse);

    /// <summary>
    /// Maps an exception to a unified PoeErrorCode.
    /// </summary>
    protected abstract PoeErrorCode MapErrorCode(Exception exception);

    /// <summary>
    /// Maps a PspResponseCode to a PoeErrorCode.
    /// </summary>
    public static PoeErrorCode MapPspResponseCodeToPoeErrorCode(PspResponseCode code) => code switch
    {
        PspResponseCode.Approved => PoeErrorCode.None,
        PspResponseCode.Declined_InsufficientFunds => PoeErrorCode.InsufficientFunds,
        PspResponseCode.Declined_CardExpired => PoeErrorCode.CardExpired,
        PspResponseCode.Declined_Other => PoeErrorCode.CardDeclined,
        PspResponseCode.Error_Timeout => PoeErrorCode.Timeout,
        PspResponseCode.Error_ServerError => PoeErrorCode.ServerError,
        PspResponseCode.Error_NetworkError => PoeErrorCode.NetworkError,
        _ => PoeErrorCode.Unknown
    };

    /// <summary>
    /// Maps a PoeErrorCode back to a PspResponseCode for error responses.
    /// </summary>
    protected static PspResponseCode MapPoeErrorToPspResponseCode(PoeErrorCode code) => code switch
    {
        PoeErrorCode.None => PspResponseCode.Approved,
        PoeErrorCode.InsufficientFunds => PspResponseCode.Declined_InsufficientFunds,
        PoeErrorCode.CardExpired => PspResponseCode.Declined_CardExpired,
        PoeErrorCode.CardDeclined => PspResponseCode.Declined_Other,
        PoeErrorCode.Timeout => PspResponseCode.Error_Timeout,
        PoeErrorCode.ServerError => PspResponseCode.Error_ServerError,
        PoeErrorCode.NetworkError => PspResponseCode.Error_NetworkError,
        _ => PspResponseCode.Error_ServerError
    };
}