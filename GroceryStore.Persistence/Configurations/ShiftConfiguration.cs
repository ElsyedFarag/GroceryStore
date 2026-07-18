using GroceryStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GroceryStore.Persistence.Configurations;

public class ShiftConfiguration : IEntityTypeConfiguration<Shift>
{
    public void Configure(EntityTypeBuilder<Shift> builder)
    {
        builder.ToTable("Shifts");

        builder.Property(s => s.CashierId).IsRequired().HasMaxLength(450); // matches Identity's default key length
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.OpeningCash).HasColumnType("decimal(18,2)");
        builder.Property(s => s.ExpectedClosingCash).HasColumnType("decimal(18,2)");
        builder.Property(s => s.CountedClosingCash).HasColumnType("decimal(18,2)");
        builder.Property(s => s.OpeningNotes).HasMaxLength(500);
        builder.Property(s => s.ClosingNotes).HasMaxLength(500);

        builder.HasIndex(s => s.CashierId);
        builder.HasIndex(s => s.Status); // fast lookup of "is there an open shift for this cashier"
        builder.HasIndex(s => s.OpenedAt);

        builder.HasOne(s => s.CashBox)
            .WithMany()
            .HasForeignKey(s => s.CashBoxId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Ignore(s => s.Variance);
        builder.HasQueryFilter(s => !s.IsDeleted);
    }
}
