using Microsoft.EntityFrameworkCore;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Repositories;

namespace PaymentOrchestration.Infrastructure.Persistence.Repositories;

public class MerchantRepository(PoeDbContext context) : IMerchantRepository
{
    public async Task<Merchant?> GetById(Guid id)
    {
        return await context.Merchants.FindAsync(id);
    }

    public async Task<Merchant?> GetByApiKeyHash(string apiKeyHash)
    {
        return await context.Merchants.FirstOrDefaultAsync(m => m.ApiKeyHash == apiKeyHash);
    }

    public async Task<IReadOnlyList<MerchantPspConfig>> GetMerchantPspConfigs(Guid merchantId)
    {
        return await context.MerchantPspConfigs
            .Where(c => c.MerchantId == merchantId)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<RoutingRule>> GetRoutingRules(Guid merchantId)
    {
        return await context.RoutingRules
            .Where(r => r.MerchantId == merchantId)
            .ToListAsync();
    }
}