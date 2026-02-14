namespace PaymentOrchestration.Domain.Events;

/// <summary>
/// Base record for all domain events in the Payment Orchestration Engine.
/// </summary>
public abstract record DomainEvent(
    Guid EventId,
    DateTime OccurredAt,
    string EventType);
