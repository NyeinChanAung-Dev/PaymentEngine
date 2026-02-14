using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Domain.Repositories;

public interface ITransactionRepository
{
    Task<Transaction> Create(Transaction transaction);
    Task<Transaction> Update(Transaction transaction);
    Task<Transaction?> GetById(Guid id);
    Task<Transaction?> GetByIdempotencyKey(string idempotencyKey);
    Task<List<Transaction>> GetRecentByCustomerId(Guid customerId, DateTime since);
}
