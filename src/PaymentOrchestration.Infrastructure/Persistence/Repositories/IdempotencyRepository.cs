using Microsoft.EntityFrameworkCore;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Repositories;

namespace PaymentOrchestration.Infrastructure.Persistence.Repositories;

public class IdempotencyRepository(PoeDbContext context) : IIdempotencyRepository
{
    public async Task<IdempotencyRecord> Create(IdempotencyRecord record)
    {
        await context.IdempotencyRecords.AddAsync(record);
        await context.SaveChangesAsync();
        return record;
    }

    public async Task<IdempotencyRecord?> GetByKey(string idempotencyKey)
    {
        return await context.IdempotencyRecords
            .FirstOrDefaultAsync(r => r.IdempotencyKey == idempotencyKey && r.ExpiresAt > DateTime.UtcNow);
    }
}