using Microsoft.EntityFrameworkCore;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Repositories;

namespace PaymentOrchestration.Infrastructure.Persistence.Repositories;

public class TransactionRepository(PoeDbContext context) : ITransactionRepository
{
    public async Task<Transaction> Create(Transaction transaction)
    {
        await context.Transactions.AddAsync(transaction);
        await context.SaveChangesAsync();
        return transaction;
    }

    public async Task<Transaction> Update(Transaction transaction)
    {
        context.Transactions.Update(transaction);
        await context.SaveChangesAsync();
        return transaction;
    }

    public async Task<Transaction?> GetById(Guid id)
    {
        return await context.Transactions.FindAsync(id);
    }

    public async Task<Transaction?> GetByIdempotencyKey(string idempotencyKey)
    {
        return await context.Transactions
            .FirstOrDefaultAsync(t => t.IdempotencyKey == idempotencyKey);
    }

    public async Task<List<Transaction>> GetRecentByCustomerId(Guid customerId, DateTime since)
    {
        return await context.Transactions
            .Where(t => t.CustomerId == customerId && t.CreatedAt >= since)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();
    }
}