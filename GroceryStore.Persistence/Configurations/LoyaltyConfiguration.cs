using GroceryStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GroceryStore.Persistence.Configurations;

public class LoyaltyAccountConfiguration : IEntityTypeConfiguration<LoyaltyAccount>
{
    public void Configure(EntityTypeBuilder<LoyaltyAccount> builder)
    {
        builder.ToTable("LoyaltyAccounts");

        builder.Property(l => l.PointsBalance).HasColumnType("decimal(18,2)");
        builder.Property(l => l.EnrolledAt).HasColumnType("TEXT");
        builder.Property(l => l.PointsExpiryDate).HasColumnType("TEXT");

        builder.HasIndex(l => l.CustomerId).IsUnique(); // One account per customer
        builder.HasIndex(l => l.IsActive);

        builder.HasOne(l => l.Customer)
            .WithOne(c => c.LoyaltyAccount)
            .HasForeignKey<LoyaltyAccount>(l => l.CustomerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasQueryFilter(l => !l.IsDeleted);
    }
}

public class LoyaltyTransactionConfiguration : IEntityTypeConfiguration<LoyaltyTransaction>
{
    public void Configure(EntityTypeBuilder<LoyaltyTransaction> builder)
    {
        builder.ToTable("LoyaltyTransactions");

        builder.Property(l => l.PointsAmount).HasColumnType("decimal(18,2)");
        builder.Property(l => l.TransactionType).IsRequired().HasMaxLength(50);
        builder.Property(l => l.CreatedAt).HasColumnType("TEXT");
        builder.Property(l => l.Notes).HasMaxLength(500);

        builder.HasIndex(l => l.LoyaltyAccountId);
        builder.HasIndex(l => l.TransactionType);
        builder.HasIndex(l => l.CreatedAt);

        builder.HasOne(l => l.LoyaltyAccount)
            .WithMany(a => a.Transactions)
            .HasForeignKey(l => l.LoyaltyAccountId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(l => l.SalesInvoice)
            .WithMany()
            .HasForeignKey(l => l.SalesInvoiceId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
