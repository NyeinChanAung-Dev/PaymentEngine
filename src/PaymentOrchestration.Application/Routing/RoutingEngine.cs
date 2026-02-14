using PaymentOrchestration.Application.Routing.Strategies;

namespace PaymentOrchestration.Application.Routing;

public class RoutingEngine(
    MerchantRuleRoutingStrategy ruleStrategy,
    AlgorithmRoutingStrategy algorithmStrategy,
    ICircuitBreakerStateProvider circuitBreakerState) : IRoutingEngine
{
    public async Task<RoutingResult> Route(RoutingContext context)
    {
        // Step 1: Apply merchant rules first
        var ruleCandidates = await ruleStrategy.Evaluate(context);

        IReadOnlyList<PspCandidate> candidates;

        if (ruleCandidates.Count > 0)
        {
            // Merchant rules matched — use rule-based candidates as primary,
            // then fill in algorithm-scored candidates that aren't already included
            var algorithmCandidates = await algorithmStrategy.Evaluate(context);
            var rulePspIds = ruleCandidates.Select(c => c.PspId).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var additionalCandidates = algorithmCandidates
                .Where(c => !rulePspIds.Contains(c.PspId))
                .ToList();

            candidates = ruleCandidates.Concat(additionalCandidates).ToList();
        }
        else
        {
            // No merchant rules matched — fall back to algorithm-based scoring
            candidates = await algorithmStrategy.Evaluate(context);
        }

        // Step 2: Filter out circuit-broken PSPs
        var eligibleCandidates = candidates
            .Where(c => !circuitBreakerState.IsOpen(c.PspId))
            .ToList();

        // Step 3: Return result
        if (eligibleCandidates.Count == 0)
        {
            return new RoutingResult(
                Success: false,
                RankedCandidates: Array.Empty<PspCandidate>(),
                FailureReason: "No eligible PSP available after filtering");
        }

        return new RoutingResult(
            Success: true,
            RankedCandidates: eligibleCandidates,
            FailureReason: null);
    }
}
