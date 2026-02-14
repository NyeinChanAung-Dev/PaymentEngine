using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Infrastructure.Persistence.Configurations;

public class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.HasKey(r => r.Id);

        builder.HasIndex(r => r.OriginalTransactionId);

        builder.Property(r => r.Amount).HasPrecision(18, 4);
        builder.Property(r => r.Status).IsRequired().HasMaxLength(32);
        builder.Property(r => r.PspRefundId).HasMaxLength(256);
    }
}
