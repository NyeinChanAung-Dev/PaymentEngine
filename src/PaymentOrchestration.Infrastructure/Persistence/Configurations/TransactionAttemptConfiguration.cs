using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Infrastructure.Persistence.Configurations;

public class TransactionAttemptConfiguration : IEntityTypeConfiguration<TransactionAttempt>
{
    public void Configure(EntityTypeBuilder<TransactionAttempt> builder)
    {
        builder.HasKey(a => a.Id);

        builder.HasIndex(a => a.TransactionId);

        builder.Property(a => a.PspId).IsRequired().HasMaxLength(128);
        builder.Property(a => a.ResponseCode).IsRequired().HasMaxLength(64);
        builder.Property(a => a.ErrorMessage).HasMaxLength(1024);
    }
}
