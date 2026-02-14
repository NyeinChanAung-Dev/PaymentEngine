using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PaymentOrchestration.Domain.Entities;
using PaymentOrchestration.Infrastructure.Persistence.Encryption;

namespace PaymentOrchestration.Infrastructure.Persistence.Configurations;

public class MerchantPspConfigConfiguration(byte[]? encryptionKey = null)
    : IEntityTypeConfiguration<MerchantPspConfig>
{
    public void Configure(EntityTypeBuilder<MerchantPspConfig> builder)
    {
        builder.HasKey(c => c.Id);

        builder.HasIndex(c => new { c.MerchantId, c.PspId });

        builder.Property(c => c.PspId).IsRequired().HasMaxLength(128);
        builder.Property(c => c.FeePercentage).HasPrecision(8, 4);
        builder.Property(c => c.FeeFixed).HasPrecision(18, 4);

        builder.Property(c => c.EncryptedCredentials)
            .IsRequired()
            .HasConversion(new EncryptionValueConverter(encryptionKey ?? new byte[32]));
    }
}
