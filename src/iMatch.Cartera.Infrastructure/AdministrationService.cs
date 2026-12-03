using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using iMatch.Cartera.Core;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace iMatch.Cartera.Infrastructure;

public sealed record UserView(string Id, string Email, string DisplayName, bool IsActive, string Role);
public sealed class AdministrationService(IDbContextFactory<ApplicationDbContext> factory, AccessService access, IServiceScopeFactory scopes)
{
    public async Task<Tenant[]> ListTenantsAsync(ClaimsPrincipal actor)
    {
        await access.RequireAsync(actor, AppPermissions.Host);
        await using var db = await factory.CreateDbContextAsync();
        return await db.Tenants.AsNoTracking().OrderBy(x => x.Name).ToArrayAsync();
    }
    public async Task<Guid> CreateTenantAsync(ClaimsPrincipal actor, string name, string email, string password)
    {
        var caller = await access.RequireAsync(actor, AppPermissions.Host);
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 160) throw new ValidationException("Indique un nombre de tenant de hasta 160 caracteres.");
        ValidateEmail(email);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await using var tx = await db.Database.BeginTransactionAsync();
        var tenant = new Tenant { Name = name.Trim() };
        db.Tenants.Add(tenant);
        db.ScopeTenantId = tenant.Id;
        db.TenantSettings.Add(new() { TenantId = tenant.Id, DisplayName = tenant.Name });
        db.HostAuditEvents.Add(new() { ActorId = caller.UserId, TargetTenantId = tenant.Id, Action = "Tenant creado" });
        await db.SaveChangesAsync();
        var user = new ApplicationUser { UserName = email.Trim(), Email = email.Trim(), EmailConfirmed = true, TenantId = tenant.Id, DisplayName = "Admin Tenant" };
        Check(await users.CreateAsync(user, password));
        Check(await users.AddToRoleAsync(user, AppRoles.TenantAdministrator));
        await tx.CommitAsync();
        return tenant.Id;
    }
    public async Task SetTenantEnabledAsync(ClaimsPrincipal actor, Guid id, bool enabled)
    {
        var caller = await access.RequireAsync(actor, AppPermissions.Host);
        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        var tenant = await db.Tenants.SingleOrDefaultAsync(t => t.Id == id) ?? throw new ValidationException("Tenant inexistente.");
        tenant.IsEnabled = enabled;
        // Deshabilitar invalida definitivamente sesiones antiguas; reactivar no las revive.
        if (!enabled)
        {
            var ids = db.Users.Where(u => u.TenantId == id).Select(u => u.Id);
            await db.UserSessions.Where(s => ids.Contains(s.UserId) && s.RevokedAtUtc == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, DateTimeOffset.UtcNow));
        }
        db.HostAuditEvents.Add(new() { ActorId = caller.UserId, TargetTenantId = id, Action = enabled ? "Tenant habilitado" : "Tenant deshabilitado" });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
    public async Task<UserView[]> ListUsersAsync(ClaimsPrincipal actor)
    {
        var caller = await access.RequireAsync(actor, AppPermissions.Users);
        await using var db = await factory.CreateDbContextAsync();
        return await (from u in db.Users where u.TenantId == caller.TenantId
                      join ur in db.UserRoles on u.Id equals ur.UserId
                      join r in db.Roles on ur.RoleId equals r.Id
                      orderby u.DisplayName select new UserView(u.Id, u.Email!, u.DisplayName, u.IsActive, r.Name!)).ToArrayAsync();
    }
    public async Task CreateUserAsync(ClaimsPrincipal actor, string name, string email, string password, string role)
    {
        var caller = await access.RequireAsync(actor, AppPermissions.Users);
        if (!AppRoles.TenantRoles.Contains(role)) throw new UnauthorizedAccessException("Rol no asignable por Admin Tenant.");
        ValidateEmail(email);
        if (string.IsNullOrWhiteSpace(name) || name.Length > 160) throw new ValidationException("Nombre de usuario inválido.");
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.ScopeTenantId = caller.TenantId;
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await using var tx = await db.Database.BeginTransactionAsync();
        var user = new ApplicationUser { TenantId = caller.TenantId, DisplayName = name.Trim(), Email = email.Trim(), UserName = email.Trim(), EmailConfirmed = true };
        Check(await users.CreateAsync(user, password));
        Check(await users.AddToRoleAsync(user, role));
        db.AuditEvents.Add(new() { TenantId = caller.TenantId!.Value, ActorId = caller.UserId, Action = "Usuario creado", Detail = user.Id });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
    public async Task UpdateUserAsync(ClaimsPrincipal actor, string id, bool active, string role)
    {
        var caller = await access.RequireAsync(actor, AppPermissions.Users);
        if (!AppRoles.TenantRoles.Contains(role)) throw new UnauthorizedAccessException("Rol no permitido.");
        if (caller.UserId == id) throw new ValidationException("Solicite a otro administrador modificar su cuenta.");
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.ScopeTenantId = caller.TenantId;
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await using var tx = await db.Database.BeginTransactionAsync();
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id && u.TenantId == caller.TenantId) ?? throw new UnauthorizedAccessException("Usuario fuera de su tenant.");
        user.IsActive = active;
        Check(await users.UpdateAsync(user));
        Check(await users.RemoveFromRolesAsync(user, await users.GetRolesAsync(user)));
        Check(await users.AddToRoleAsync(user, role));
        Check(await users.UpdateSecurityStampAsync(user));
        await db.UserSessions.Where(x => x.UserId == id && x.RevokedAtUtc == null).ExecuteUpdateAsync(x => x.SetProperty(s => s.RevokedAtUtc, DateTimeOffset.UtcNow));
        db.AuditEvents.Add(new() { TenantId = caller.TenantId!.Value, ActorId = caller.UserId, Action = "Usuario actualizado y sesiones revocadas", Detail = $"{id}; activo={active}; rol={role}" });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
    public async Task<TenantSettings> GetSettingsAsync(ClaimsPrincipal actor)
    {
        await using var db = await access.OpenTenantAsync(actor, AppPermissions.Settings);
        return await db.TenantSettings.AsNoTracking().SingleAsync();
    }
    public async Task SaveSettingsAsync(ClaimsPrincipal actor, string name, string timeZone)
    {
        var caller = await access.RequireAsync(actor, AppPermissions.Settings);
        if (string.IsNullOrWhiteSpace(name) || name.Length > 160) throw new ValidationException("Nombre inválido.");
        try { TimeZoneInfo.FindSystemTimeZoneById(timeZone); } catch (TimeZoneNotFoundException) { throw new ValidationException("Zona horaria inválida."); }
        await using var db = await access.OpenTenantAsync(actor, AppPermissions.Settings);
        var settings = await db.TenantSettings.SingleAsync();
        settings.DisplayName = name.Trim(); settings.TimeZone = timeZone;
        db.AuditEvents.Add(new() { TenantId = caller.TenantId!.Value, ActorId = caller.UserId, Action = "Configuración del tenant modificada" });
        await db.SaveChangesAsync();
    }
    public async Task<AuditEvent[]> ListAuditAsync(ClaimsPrincipal actor)
    {
        await using var db = await access.OpenTenantAsync(actor, AppPermissions.Audit);
        return await db.AuditEvents.AsNoTracking().OrderByDescending(x => x.OccurredAtUtc).Take(200).ToArrayAsync();
    }
    private static void ValidateEmail(string email)
    { if (email.Length > 254 || !new EmailAddressAttribute().IsValid(email)) throw new ValidationException("Correo electrónico inválido."); }
    private static void Check(IdentityResult result)
    { if (!result.Succeeded) throw new ValidationException(string.Join(" ", result.Errors.Select(x => x.Description))); }
}
