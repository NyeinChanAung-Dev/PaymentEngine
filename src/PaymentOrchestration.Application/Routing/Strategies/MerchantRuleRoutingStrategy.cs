using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Application.Routing.Strategies;

public class MerchantRuleRoutingStrategy : IRoutingStrategy
{
    public Task<IReadOnlyList<PspCandidate>> Evaluate(RoutingContext context)
    {
        var matchingRules = context.MerchantConfig.RoutingRules
            .Where(rule => RuleMatches(rule, context))
            .OrderBy(rule => rule.Priority)
            .ToList();

        var activePspIds = context.MerchantConfig.PspConfigs
            .Where(c => c.IsActive)
            .Select(c => c.PspId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var candidates = matchingRules
            .Where(rule => activePspIds.Contains(rule.TargetPspId))
            .Select((rule, index) => new PspCandidate(
                PspId: rule.TargetPspId,
                Score: 1000m - index,
                EstimatedFee: 0m,
                SuccessRate: 0.0,
                AverageLatency: TimeSpan.Zero))
            .ToList();

        return Task.FromResult<IReadOnlyList<PspCandidate>>(candidates);
    }

    private static bool RuleMatches(RoutingRule rule, RoutingContext context)
    {
        if (rule.Currency is not null &&
            !string.Equals(rule.Currency, context.Currency, StringComparison.OrdinalIgnoreCase))
            return false;

        if (rule.Country is not null &&
            !string.Equals(rule.Country, context.CustomerCountry, StringComparison.OrdinalIgnoreCase))
            return false;

        if (rule.PaymentMethodType is not null &&
            !string.Equals(rule.PaymentMethodType, context.PaymentMethodType, StringComparison.OrdinalIgnoreCase))
            return false;

        if (rule.MinAmount.HasValue && context.Amount < rule.MinAmount.Value)
            return false;

        if (rule.MaxAmount.HasValue && context.Amount > rule.MaxAmount.Value)
            return false;

        return true;
    }
}
