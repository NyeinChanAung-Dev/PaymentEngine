namespace PaymentOrchestration.Application.Routing;

public record RoutingResult(
    bool Success,
    IReadOnlyList<PspCandidate> RankedCandidates,
    string? FailureReason);
