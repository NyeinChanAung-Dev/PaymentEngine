using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Repositories;

namespace PaymentOrchestration.Infrastructure.Persistence.Repositories;

public class RefundRepository(PoeDbContext context) : IRefundRepository
{
    public async Task<Refund> Create(Refund refund)
    {
        await context.Refunds.AddAsync(refund);
        await context.SaveChangesAsync();
        return refund;
    }

    public async Task<Refund> Update(Refund refund)
    {
        context.Refunds.Update(refund);
        await context.SaveChangesAsync();
        return refund;
    }

    public async Task<Refund?> GetById(Guid id)
    {
        return await context.Refunds.FindAsync(id);
    }
}