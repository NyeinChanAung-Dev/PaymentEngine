using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Domain.Repositories;

public interface IOutboxEventRepository
{
    Task<OutboxEvent> Create(OutboxEvent outboxEvent);
    Task<IReadOnlyList<OutboxEvent>> GetUnpublished();
    Task MarkAsPublished(Guid id);
}
