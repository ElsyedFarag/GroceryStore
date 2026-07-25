using GroceryStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GroceryStore.Persistence.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");

        builder.Property(p => p.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(p => p.Barcode)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(p => p.Description)
            .HasMaxLength(1000);

        builder.Property(p => p.ImagePath)
            .HasMaxLength(500);

        builder.Property(p => p.PurchasePrice).HasColumnType("decimal(18,2)");
        builder.Property(p => p.SellingPrice).HasColumnType("decimal(18,2)");
        builder.Property(p => p.CurrentStock)
            .HasColumnType("decimal(18,3)")
            .IsConcurrencyToken(); // see CreateAsync/ApproveAsync callers: catch DbUpdateConcurrencyException and surface a "quantity changed, retry" error instead of oversell
        builder.Property(p => p.MinimumStock).HasColumnType("decimal(18,3)");

        // Nullable: not every product expires (e.g. cleaning supplies, packaging).
        builder.Property(p => p.ExpiryDate);
        builder.HasIndex(p => p.ExpiryDate); // speeds up the near-expiry notification scan

        // Barcode must be unique (per spec) among non-deleted products.
        builder.HasIndex(p => p.Barcode)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");

        builder.HasIndex(p => p.Name);

        builder.HasOne(p => p.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict); // don't allow deleting a category that still has products

        builder.HasOne(p => p.Unit)
            .WithMany(u => u.Products)
            .HasForeignKey(p => p.UnitId)
            .OnDelete(DeleteBehavior.Restrict);

        // Optional: which supplier to reorder from once this product hits its reorder point.
        builder.HasOne(p => p.PreferredSupplier)
            .WithMany(s => s.PreferredForProducts)
            .HasForeignKey(p => p.PreferredSupplierId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasQueryFilter(p => !p.IsDeleted);

        builder.Ignore(p => p.IsLowStock); // computed property, not mapped
        builder.Ignore(p => p.IsExpired);
        builder.Ignore(p => p.IsNearExpiry);
    }
}
