using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GroceryStore.Persistence;

/// <summary>
/// Used only by the EF Core CLI tools at design time, e.g.:
///   dotnet ef migrations add InitialCreate -p GroceryStore.Persistence -s GroceryStore.Web
/// The connection string here is only used for scaffolding migrations, never at runtime
/// (the Web project's appsettings.json / DependencyInjection.AddPersistence supplies the real one).
/// </summary>
public class GroceryStoreDbContextFactory : IDesignTimeDbContextFactory<GroceryStoreDbContext>
{
    public GroceryStoreDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<GroceryStoreDbContext>();
        optionsBuilder.UseSqlServer(
            "Server=(localdb)\\mssqllocaldb;Database=GroceryStoreDb;Trusted_Connection=True;MultipleActiveResultSets=true");

        return new GroceryStoreDbContext(optionsBuilder.Options);
    }
}
