using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
namespace iMatch.Cartera.Infrastructure;
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    private static readonly IServiceProvider ModelServices = new ServiceCollection()
        .Configure<IdentityOptions>(o => o.Stores.SchemaVersion = IdentitySchemaVersions.Version3)
        .BuildServiceProvider();

    public static DbContextOptions<ApplicationDbContext> CreateOptions(string connection) =>
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseApplicationServiceProvider(ModelServices)
            .UseNpgsql(connection, p => p.MigrationsHistoryTable("__EFMigrationsHistory", "cartera")).Options;

    public ApplicationDbContext CreateDbContext(string[] args) => new(CreateOptions(
        Environment.GetEnvironmentVariable("CARTERA_MIGRATION_CONNECTION") ?? "Host=localhost;Database=imatch_cartera;Username=design_time"));
}
