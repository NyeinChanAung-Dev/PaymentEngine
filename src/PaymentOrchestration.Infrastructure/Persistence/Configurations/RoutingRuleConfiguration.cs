using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Infrastructure.Persistence.Configurations;

public class RoutingRuleConfiguration : IEntityTypeConfiguration<RoutingRule>
{
    public void Configure(EntityTypeBuilder<RoutingRule> builder)
    {
        builder.HasKey(r => r.Id);

        builder.HasIndex(r => r.MerchantId);

        builder.Property(r => r.Currency).HasMaxLength(3);
        builder.Property(r => r.Country).HasMaxLength(3);
        builder.Property(r => r.PaymentMethodType).HasMaxLength(32);
        builder.Property(r => r.MinAmount).HasPrecision(18, 4);
        builder.Property(r => r.MaxAmount).HasPrecision(18, 4);
        builder.Property(r => r.TargetPspId).IsRequired().HasMaxLength(128);
    }
}
