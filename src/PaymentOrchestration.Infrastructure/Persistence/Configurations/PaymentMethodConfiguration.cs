using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Infrastructure.Persistence.Configurations;

public class PaymentMethodConfiguration : IEntityTypeConfiguration<PaymentMethod>
{
    public void Configure(EntityTypeBuilder<PaymentMethod> builder)
    {
        builder.HasKey(p => p.Id);

        builder.HasIndex(p => p.CustomerId);

        builder.Property(p => p.Token).IsRequired().HasMaxLength(512);
        builder.Property(p => p.LastFourDigits).IsRequired().HasMaxLength(4);
        builder.Property(p => p.CardBrand).IsRequired().HasMaxLength(32);
        builder.Property(p => p.ExpiryMonth).IsRequired().HasMaxLength(2);
        builder.Property(p => p.ExpiryYear).IsRequired().HasMaxLength(4);
    }
}
