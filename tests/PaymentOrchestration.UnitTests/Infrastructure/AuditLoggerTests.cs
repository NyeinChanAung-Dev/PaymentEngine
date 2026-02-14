using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PaymentOrchestration.Domain.Services;
using PaymentOrchestration.Infrastructure.Configuration;
using PaymentOrchestration.Infrastructure.Persistence;
using PaymentOrchestration.Infrastructure.Services;

namespace PaymentOrchestration.UnitTests.Infrastructure;

public class AuditLoggerTests
{
    private static PoeDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<PoeDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var appSettings = new AppSettings
        {
            Encryption = new EncryptionKeyOptions { Key = Convert.ToBase64String(new byte[32]) }
        };
        return new PoeDbContext(options, Options.Create(appSettings));
    }

    [Fact]
    public async Task Log_ShouldPersistAuditLogEntry()
    {
        using var dbContext = CreateDbContext();
        var logger = new AuditLogger(dbContext);
        var entry = new AuditEntry(
            Actor: "user@example.com",
            Action: "CreateTransaction",
            ResourceType: "Transaction",
            ResourceId: "txn-123",
            Timestamp: new DateTime(2025, 1, 15, 10, 30, 0, DateTimeKind.Utc),
            Metadata: null);

        await logger.Log(entry);

        var saved = await dbContext.AuditLogs.SingleAsync();
        saved.Actor.Should().Be("user@example.com");
        saved.Action.Should().Be("CreateTransaction");
        saved.ResourceType.Should().Be("Transaction");
        saved.ResourceId.Should().Be("txn-123");
        saved.Timestamp.Should().Be(new DateTime(2025, 1, 15, 10, 30, 0, DateTimeKind.Utc));
        saved.Metadata.Should().BeNull();
        saved.Id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Log_WithMetadata_ShouldSerializeMetadataAsJson()
    {
        using var dbContext = CreateDbContext();
        var logger = new AuditLogger(dbContext);
        var metadata = new Dictionary<string, string>
        {
            ["oldStatus"] = "Pending",
            ["newStatus"] = "Succeeded"
        };
        var entry = new AuditEntry(
            Actor: "system",
            Action: "UpdateStatus",
            ResourceType: "Transaction",
            ResourceId: "txn-456",
            Timestamp: DateTime.UtcNow,
            Metadata: metadata);

        await logger.Log(entry);

        var saved = await dbContext.AuditLogs.SingleAsync();
        saved.Metadata.Should().NotBeNull();
        var deserialized = JsonSerializer.Deserialize<Dictionary<string, string>>(saved.Metadata!);
        deserialized.Should().ContainKey("oldStatus").WhoseValue.Should().Be("Pending");
        deserialized.Should().ContainKey("newStatus").WhoseValue.Should().Be("Succeeded");
    }

    [Fact]
    public async Task Log_MultipleCalls_ShouldCreateSeparateEntries()
    {
        using var dbContext = CreateDbContext();
        var logger = new AuditLogger(dbContext);

        await logger.Log(new AuditEntry("actor1", "Action1", "Type1", "id1", DateTime.UtcNow, null));
        await logger.Log(new AuditEntry("actor2", "Action2", "Type2", "id2", DateTime.UtcNow, null));

        var count = await dbContext.AuditLogs.CountAsync();
        count.Should().Be(2);
    }
}