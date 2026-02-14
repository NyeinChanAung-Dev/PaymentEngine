using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PaymentOrchestration.Domain.Entities;

namespace PaymentOrchestration.Infrastructure.Persistence.Configurations;

public class OutboxEventConfiguration : IEntityTypeConfiguration<OutboxEvent>
{
    public void Configure(EntityTypeBuilder<OutboxEvent> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.IsPublished);

        builder.Property(e => e.EventType).IsRequired().HasMaxLength(128);
        builder.Property(e => e.Payload).IsRequired();
    }
}
