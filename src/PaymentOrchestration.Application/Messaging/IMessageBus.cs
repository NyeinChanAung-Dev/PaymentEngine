using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Application.Messaging;

public interface IMessageBus
{
    Task Publish(OutboxEvent outboxEvent);
}
