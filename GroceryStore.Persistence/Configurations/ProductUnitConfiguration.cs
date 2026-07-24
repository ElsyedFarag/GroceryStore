using GroceryStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GroceryStore.Persistence.Configurations;

public class ProductUnitConfiguration : IEntityTypeConfiguration<ProductUnit>
{
    public void Configure(EntityTypeBuilder<ProductUnit> builder)
    {
        builder.ToTable("ProductUnits");

        builder.Property(pu => pu.ConversionFactor).HasColumnType("decimal(18,3)");
        builder.Property(pu => pu.PurchasePrice).HasColumnType("decimal(18,2)");
        builder.Property(pu => pu.SellingPrice).HasColumnType("decimal(18,2)");

        // A product can't have the same extra unit listed twice.
        builder.HasIndex(pu => new { pu.ProductId, pu.UnitId }).IsUnique();

        builder.HasOne(pu => pu.Product)
            .WithMany(p => p.ProductUnits)
            .HasForeignKey(pu => pu.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(pu => pu.Unit)
            .WithMany()
            .HasForeignKey(pu => pu.UnitId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
