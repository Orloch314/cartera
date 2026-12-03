using iMatch.Cartera.Core;
using iMatch.Cartera.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
namespace iMatch.Cartera.Web.Services;
public static class Bootstrap
{
    public static async Task RunAsync(IServiceProvider services, IConfiguration config)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (!db.Database.GetMigrations().Any() || (await db.Database.GetPendingMigrationsAsync()).Any()) throw new InvalidOperationException("Genere y aplique primero las migraciones.");
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in AppRoles.All) if (!await roles.RoleExistsAsync(role)) Check(await roles.CreateAsync(new IdentityRole(role)));
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = config["Bootstrap:Email"] ?? throw new InvalidOperationException("Configure Bootstrap:Email externamente.");
        if (await users.FindByEmailAsync(email) is not null) { Console.WriteLine("El administrador indicado ya existe; no se modificó."); return; }
        if (await db.UserRoles.AnyAsync(ur => db.Roles.Any(r => r.Id == ur.RoleId && r.Name == AppRoles.HostAdministrator))) throw new InvalidOperationException("El administrador inicial ya fue creado.");
        var password = config["Bootstrap:Password"] ?? throw new InvalidOperationException("Configure Bootstrap:Password externamente.");
        await using var tx = await db.Database.BeginTransactionAsync();
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = "Administrador general" };
        Check(await users.CreateAsync(user, password)); Check(await users.AddToRoleAsync(user, AppRoles.HostAdministrator));
        db.HostAuditEvents.Add(new() { ActorId = user.Id, Action = "Administrador inicial creado" });
        await db.SaveChangesAsync(); await tx.CommitAsync();
        Console.WriteLine("Administrador inicial creado. La contraseña no se muestra ni se registra.");
    }
    private static void Check(IdentityResult result)
    { if (!result.Succeeded) throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description))); }
}
