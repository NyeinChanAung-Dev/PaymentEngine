using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Infrastructure.Persistence.Configurations;

public class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.HasKey(t => t.Id);

        builder.HasIndex(t => t.IdempotencyKey).IsUnique();
        builder.HasIndex(t => t.MerchantId);
        builder.HasIndex(t => t.Status);

        builder.Property(t => t.IdempotencyKey).IsRequired().HasMaxLength(256);
        builder.Property(t => t.Currency).IsRequired().HasMaxLength(3);
        builder.Property(t => t.Amount).HasPrecision(18, 4);
        builder.Property(t => t.PaymentMethodToken).IsRequired().HasMaxLength(512);
        builder.Property(t => t.CustomerCountry).HasMaxLength(3);
        builder.Property(t => t.PspIdUsed).HasMaxLength(128);
        builder.Property(t => t.PspTransactionId).HasMaxLength(256);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(32);

        builder.Property(t => t.UpdatedAt).IsConcurrencyToken();
    }
}
