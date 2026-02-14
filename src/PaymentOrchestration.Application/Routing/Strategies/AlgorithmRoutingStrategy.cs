namespace PaymentOrchestration.Application.Routing.Strategies;

public class AlgorithmRoutingStrategy(IPspPerformanceDataProvider performanceProvider) : IRoutingStrategy
{
    private const decimal SuccessRateWeight = 0.5m;
    private const decimal LatencyWeight = 0.3m;
    private const decimal FeeWeight = 0.2m;

    public async Task<IReadOnlyList<PspCandidate>> Evaluate(RoutingContext context)
    {
        var activePspConfigs = context.MerchantConfig.PspConfigs
            .Where(c => c.IsActive)
            .ToList();

        if (activePspConfigs.Count == 0)
            return Array.Empty<PspCandidate>();

        var candidates = new List<PspCandidate>();

        foreach (var config in activePspConfigs)
        {
            var metrics = await performanceProvider.GetMetrics(config.PspId);
            var estimatedFee = config.FeePercentage / 100m * context.Amount + config.FeeFixed;

            candidates.Add(new PspCandidate(
                PspId: config.PspId,
                Score: 0m, // placeholder, scored below
                EstimatedFee: estimatedFee,
                SuccessRate: metrics.SuccessRate,
                AverageLatency: metrics.AverageLatency));
        }

        return ScoreAndRank(candidates);
    }

    private static IReadOnlyList<PspCandidate> ScoreAndRank(List<PspCandidate> candidates)
    {
        if (candidates.Count == 0)
            return candidates;

        var maxLatencyMs = candidates.Max(c => c.AverageLatency.TotalMilliseconds);
        var maxFee = candidates.Max(c => c.EstimatedFee);

        return candidates
            .Select(c =>
            {
                var normalizedSuccessRate = (decimal)c.SuccessRate;

                var normalizedLatency = maxLatencyMs > 0
                    ? 1m - (decimal)(c.AverageLatency.TotalMilliseconds / maxLatencyMs)
                    : 1m;

                var normalizedFee = maxFee > 0
                    ? 1m - c.EstimatedFee / maxFee
                    : 1m;

                var score = normalizedSuccessRate * SuccessRateWeight
                          + normalizedLatency * LatencyWeight
                          + normalizedFee * FeeWeight;

                return c with { Score = Math.Round(score, 6) };
            })
            .OrderByDescending(c => c.Score)
            .ToList();
    }
}
