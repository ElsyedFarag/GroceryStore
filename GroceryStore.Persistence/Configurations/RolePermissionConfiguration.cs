using GroceryStore.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GroceryStore.Persistence.Configurations;

public class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("RolePermissions");

        builder.Property(r => r.RoleName).IsRequired().HasMaxLength(64);
        builder.Property(r => r.Permission).IsRequired().HasMaxLength(128);

        // A role either has a permission or it doesn't — no duplicate grants.
        builder.HasIndex(r => new { r.RoleName, r.Permission }).IsUnique();
    }
}
