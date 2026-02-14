using Microsoft.EntityFrameworkCore;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Repositories;

namespace PaymentOrchestration.Infrastructure.Persistence.Repositories;

public class OutboxEventRepository(PoeDbContext context) : IOutboxEventRepository
{
    public async Task<OutboxEvent> Create(OutboxEvent outboxEvent)
    {
        await context.OutboxEvents.AddAsync(outboxEvent);
        await context.SaveChangesAsync();
        return outboxEvent;
    }

    public async Task<IReadOnlyList<OutboxEvent>> GetUnpublished()
    {
        return await context.OutboxEvents
            .Where(e => !e.IsPublished)
            .ToListAsync();
    }

    public async Task MarkAsPublished(Guid id)
    {
        var outboxEvent = await context.OutboxEvents.FindAsync(id);
        if (outboxEvent is not null)
        {
            outboxEvent.IsPublished = true;
            outboxEvent.PublishedAt = DateTime.UtcNow;
            await context.SaveChangesAsync();
        }
    }
}