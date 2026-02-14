using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Infrastructure.Configuration;
using PaymentOrchestration.Infrastructure.Persistence.Configurations;

namespace PaymentOrchestration.Infrastructure.Persistence;

public class PoeDbContext(
    DbContextOptions<PoeDbContext> options,
    IOptions<AppSettings> appSettings
) : DbContext(options)
{
    private readonly byte[] _encryptionKey = appSettings.Value.Encryption.GetKeyBytes();

    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<TransactionAttempt> TransactionAttempts => Set<TransactionAttempt>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<PaymentMethod> PaymentMethods => Set<PaymentMethod>();
    public DbSet<Merchant> Merchants => Set<Merchant>();
    public DbSet<MerchantPspConfig> MerchantPspConfigs => Set<MerchantPspConfig>();
    public DbSet<RoutingRule> RoutingRules => Set<RoutingRule>();
    public DbSet<Refund> Refunds => Set<Refund>();
    public DbSet<OutboxEvent> OutboxEvents => Set<OutboxEvent>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new TransactionConfiguration());
        modelBuilder.ApplyConfiguration(new TransactionAttemptConfiguration());
        modelBuilder.ApplyConfiguration(new CustomerConfiguration());
        modelBuilder.ApplyConfiguration(new PaymentMethodConfiguration());
        modelBuilder.ApplyConfiguration(new MerchantConfiguration());
        modelBuilder.ApplyConfiguration(new MerchantPspConfigConfiguration(_encryptionKey));
        modelBuilder.ApplyConfiguration(new RoutingRuleConfiguration());
        modelBuilder.ApplyConfiguration(new RefundConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxEventConfiguration());
        modelBuilder.ApplyConfiguration(new AuditLogConfiguration());
        modelBuilder.ApplyConfiguration(new IdempotencyRecordConfiguration());
    }
}