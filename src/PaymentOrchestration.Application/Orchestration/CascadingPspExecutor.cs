using System.Diagnostics;
using PaymentOrchestration.Application.PspConnectors;
using PaymentOrchestration.Application.Routing;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Enums;

namespace PaymentOrchestration.Application.Orchestration;

public class CascadingPspExecutor : ICascadingPspExecutor
{
    public const int MaxAttempts = 3;

    public async Task<CascadeResult> ExecuteWithCascade(
        Guid transactionId,
        RoutingResult routingResult,
        PspChargeRequest chargeRequest,
        IReadOnlyDictionary<string, IPspConnector> connectors)
    {
        var attempts = new List<TransactionAttempt>();
        var candidates = routingResult.RankedCandidates;

        for (int i = 0; i < candidates.Count && attempts.Count < MaxAttempts; i++)
        {
            var candidate = candidates[i];

            if (!connectors.TryGetValue(candidate.PspId, out var connector))
                continue;

            var attemptNumber = attempts.Count + 1;
            var stopwatch = Stopwatch.StartNew();

            PspChargeResponse response;
            try
            {
                response = await connector.Charge(chargeRequest);
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                attempts.Add(CreateAttempt(
                    transactionId, candidate.PspId, attemptNumber,
                    PspResponseCode.Error_NetworkError, ex.Message, (int)stopwatch.ElapsedMilliseconds));
                continue;
            }

            stopwatch.Stop();
            attempts.Add(CreateAttempt(
                transactionId, candidate.PspId, attemptNumber,
                response.Code, response.ErrorMessage, (int)stopwatch.ElapsedMilliseconds));

            if (response.Code == PspResponseCode.Approved)
            {
                return new CascadeResult(
                    Success: true,
                    IsDeclined: false,
                    Response: response,
                    ProcessedByPspId: candidate.PspId,
                    Attempts: attempts.AsReadOnly());
            }

            if (IsDefinitiveDecline(response.Code))
            {
                return new CascadeResult(
                    Success: false,
                    IsDeclined: true,
                    Response: response,
                    ProcessedByPspId: null,
                    Attempts: attempts.AsReadOnly());
            }

            // Transient error — continue to next candidate
        }

        // All attempts exhausted or no more candidates
        var lastResponse = attempts.Count > 0
            ? new PspChargeResponse(false, null, attempts[^1].ResponseCode.ToEnum(), attempts[^1].ErrorMessage)
            : null;

        return new CascadeResult(
            Success: false,
            IsDeclined: false,
            Response: lastResponse,
            ProcessedByPspId: null,
            Attempts: attempts.AsReadOnly());
    }

    public static bool IsTransientError(PspResponseCode code) =>
        code is PspResponseCode.Error_Timeout
            or PspResponseCode.Error_ServerError
            or PspResponseCode.Error_NetworkError;

    public static bool IsDefinitiveDecline(PspResponseCode code) =>
        code is PspResponseCode.Declined_InsufficientFunds
            or PspResponseCode.Declined_CardExpired
            or PspResponseCode.Declined_Other;

    private static TransactionAttempt CreateAttempt(
        Guid transactionId, string pspId, int attemptNumber,
        PspResponseCode code, string? errorMessage, int latencyMs) =>
        new()
        {
            Id = Guid.NewGuid(),
            TransactionId = transactionId,
            PspId = pspId,
            AttemptNumber = attemptNumber,
            ResponseCode = code.ToString(),
            ErrorMessage = errorMessage,
            LatencyMs = latencyMs,
            AttemptedAt = DateTime.UtcNow
        };
}

internal static class PspResponseCodeExtensions
{
    public static PspResponseCode ToEnum(this string value) =>
        Enum.Parse<PspResponseCode>(value);
}
