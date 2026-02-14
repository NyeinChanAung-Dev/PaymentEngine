using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Domain.Repositories;

public interface IMerchantRepository
{
    Task<Merchant?> GetById(Guid id);
    Task<Merchant?> GetByApiKeyHash(string apiKeyHash);
    Task<IReadOnlyList<MerchantPspConfig>> GetMerchantPspConfigs(Guid merchantId);
    Task<IReadOnlyList<RoutingRule>> GetRoutingRules(Guid merchantId);
}
