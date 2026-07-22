using GroceryStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GroceryStore.Persistence.Configurations;

public class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages");

        builder.Property(o => o.Type).HasConversion<string>().HasMaxLength(30);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.LastError).HasMaxLength(1000);

        // OutboxDispatcherJob's core query: "give me Pending rows that are due now" — this index
        // keeps that cheap even once the table has a long history of Sent/Abandoned rows.
        builder.HasIndex(o => new { o.Status, o.NextAttemptAtUtc });
        builder.HasIndex(o => o.SalesInvoiceId);
    }
}
