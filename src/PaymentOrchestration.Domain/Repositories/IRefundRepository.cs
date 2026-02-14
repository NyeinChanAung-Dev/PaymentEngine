using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Domain.Repositories;

public interface IRefundRepository
{
    Task<Refund> Create(Refund refund);
    Task<Refund> Update(Refund refund);
    Task<Refund?> GetById(Guid id);
}
