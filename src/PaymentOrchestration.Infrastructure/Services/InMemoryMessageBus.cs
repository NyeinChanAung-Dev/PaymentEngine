using Microsoft.Extensions.Logging;
using PaymentOrchestration.Application.Messaging;
using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Infrastructure.Services;

/// <summary>
/// A no-op/stub implementation of IMessageBus that logs events without
/// dispatching to an actual message bus. Suitable for development and testing.
/// </summary>
public class InMemoryMessageBus(ILogger<InMemoryMessageBus> logger) : IMessageBus
{
    public Task Publish(OutboxEvent outboxEvent)
    {
        logger.LogInformation(
            "InMemoryMessageBus: Published event {EventId} of type {EventType} for transaction {TransactionId}",
            outboxEvent.Id, outboxEvent.EventType, outboxEvent.TransactionId);
        return Task.CompletedTask;
    }
}