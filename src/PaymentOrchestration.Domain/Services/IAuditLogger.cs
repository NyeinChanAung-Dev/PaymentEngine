namespace PaymentOrchestration.Domain.Services;

public interface IAuditLogger
{
    Task Log(AuditEntry entry);
}

public record AuditEntry(
    string Actor,
    string Action,
    string ResourceType,
    string ResourceId,
    DateTime Timestamp,
    Dictionary<string, string>? Metadata);
