namespace PaymentOrchestration.Application.Routing;

public record PspCandidate(
    string PspId,
    decimal Score,
    decimal EstimatedFee,
    double SuccessRate,
    TimeSpan AverageLatency);
