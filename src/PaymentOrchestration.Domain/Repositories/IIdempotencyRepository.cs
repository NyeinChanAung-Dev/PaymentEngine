using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Domain.Repositories;

public interface IIdempotencyRepository
{
    Task<IdempotencyRecord> Create(IdempotencyRecord record);
    Task<IdempotencyRecord?> GetByKey(string idempotencyKey);
}
