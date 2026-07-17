using GroceryStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GroceryStore.Persistence.Configurations;

public class InventoryTransactionConfiguration : IEntityTypeConfiguration<InventoryTransaction>
{
    public void Configure(EntityTypeBuilder<InventoryTransaction> builder)
    {
        builder.ToTable("InventoryTransactions");

        builder.Property(t => t.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.QuantityChange).HasColumnType("decimal(18,3)");
        builder.Property(t => t.StockBalanceAfter).HasColumnType("decimal(18,3)");
        builder.Property(t => t.ReferenceType).HasMaxLength(50);
        builder.Property(t => t.Notes).HasMaxLength(500);
        builder.Property(t => t.CreatedBy).HasMaxLength(450);

        // Ledger is queried heavily by product+date and by reference document.
        builder.HasIndex(t => new { t.ProductId, t.Date });
        builder.HasIndex(t => new { t.ReferenceType, t.ReferenceId });

        builder.HasOne(t => t.Product)
            .WithMany(p => p.InventoryTransactions)
            .HasForeignKey(t => t.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class InventoryCountConfiguration : IEntityTypeConfiguration<InventoryCount>
{
    public void Configure(EntityTypeBuilder<InventoryCount> builder)
    {
        builder.ToTable("InventoryCounts");

        builder.Property(c => c.CountNumber).IsRequired().HasMaxLength(50);
        builder.Property(c => c.Notes).HasMaxLength(1000);

        builder.HasIndex(c => c.CountNumber).IsUnique();

        builder.HasMany(c => c.Items)
            .WithOne(i => i.InventoryCount)
            .HasForeignKey(i => i.InventoryCountId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasQueryFilter(c => !c.IsDeleted);
    }
}

public class InventoryCountItemConfiguration : IEntityTypeConfiguration<InventoryCountItem>
{
    public void Configure(EntityTypeBuilder<InventoryCountItem> builder)
    {
        builder.ToTable("InventoryCountItems");

        builder.Property(i => i.SystemQuantity).HasColumnType("decimal(18,3)");
        builder.Property(i => i.CountedQuantity).HasColumnType("decimal(18,3)");

        builder.HasOne(i => i.Product)
            .WithMany()
            .HasForeignKey(i => i.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Ignore(i => i.Difference);
    }
}
