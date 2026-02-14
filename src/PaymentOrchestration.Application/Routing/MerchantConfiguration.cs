using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Application.Routing;

public record MerchantConfiguration(
    Guid MerchantId,
    IReadOnlyList<MerchantPspConfig> PspConfigs,
    IReadOnlyList<RoutingRule> RoutingRules);
