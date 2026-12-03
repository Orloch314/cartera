using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
namespace iMatch.Cartera.Infrastructure;
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseNpgsql(Environment.GetEnvironmentVariable("CARTERA_MIGRATION_CONNECTION") ?? "Host=localhost;Database=imatch_cartera;Username=design_time", p => p.MigrationsHistoryTable("__EFMigrationsHistory", "cartera")).Options);
}
