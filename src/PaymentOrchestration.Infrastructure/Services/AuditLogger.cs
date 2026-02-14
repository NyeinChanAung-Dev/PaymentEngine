using System.Text.Json;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Domain.Services;
using PaymentOrchestration.Infrastructure.Persistence;

namespace PaymentOrchestration.Infrastructure.Services;

public class AuditLogger(PoeDbContext dbContext) : IAuditLogger
{
    public async Task Log(AuditEntry entry)
    {
        var auditLog = new AuditLog
        {
            Id = Guid.NewGuid(),
            Actor = entry.Actor,
            Action = entry.Action,
            ResourceType = entry.ResourceType,
            ResourceId = entry.ResourceId,
            Timestamp = entry.Timestamp,
            Metadata = entry.Metadata is not null
                ? JsonSerializer.Serialize(entry.Metadata)
                : null
        };

        dbContext.AuditLogs.Add(auditLog);
        await dbContext.SaveChangesAsync();
    }
}