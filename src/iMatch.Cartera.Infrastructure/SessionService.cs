using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace iMatch.Cartera.Infrastructure;

public sealed class SessionService(IDbContextFactory<ApplicationDbContext> factory, AccessService access)
{
    public async Task SigningInAsync(CookieSigningInContext context)
    {
        var userId = context.Principal!.FindFirstValue(ClaimTypes.NameIdentifier)!;
        await using var db = await factory.CreateDbContextAsync();
        // Un refresh de contraseña o inicio nuevo reemplaza el sid del principal.
        var identity = (ClaimsIdentity)context.Principal!.Identity!;
        foreach (var claim in identity.FindAll(AccessService.SessionClaim).ToArray()) identity.RemoveClaim(claim);
        var session = new UserSession { UserId = userId };
        db.UserSessions.Add(session);
        var user = await db.Users.AsNoTracking().SingleAsync(x => x.Id == userId);
        if (user.TenantId is { } tenantId)
        {
            db.ScopeTenantId = tenantId;
            db.AuditEvents.Add(new() { TenantId = tenantId, ActorId = userId, Action = "Sesión iniciada" });
        }
        else db.HostAuditEvents.Add(new() { ActorId = userId, Action = "Sesión iniciada" });
        await db.SaveChangesAsync();
        identity.AddClaim(new(AccessService.SessionClaim, session.Id.ToString()));
    }
    public async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        // La comprobación de sello, cuenta, tenant y sesión se hace contra base en cada petición.
        // No reconstruir el principal con el validador estándar: perdería el sid persistido.
        if (context.Principal is null || await access.ResolveAsync(context.Principal) is null) context.RejectPrincipal();
    }
    public async Task RevokeCurrentAsync(ClaimsPrincipal actor)
    {
        if (!Guid.TryParse(actor.FindFirstValue(AccessService.SessionClaim), out var id)) return;
        await using var db = await factory.CreateDbContextAsync();
        var userId = actor.FindFirstValue(ClaimTypes.NameIdentifier);
        await db.UserSessions.Where(s => s.Id == id && s.UserId == userId && s.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, DateTimeOffset.UtcNow));
    }
    public async Task<UserSession[]> ListOwnAsync(ClaimsPrincipal actor)
    {
        var scope = await access.ResolveAsync(actor) ?? throw new UnauthorizedAccessException("Sesión inválida.");
        await using var db = await factory.CreateDbContextAsync();
        return await db.UserSessions.AsNoTracking().Where(x => x.UserId == scope.UserId && x.RevokedAtUtc == null && x.ExpiresAtUtc > DateTimeOffset.UtcNow).OrderByDescending(x => x.CreatedAtUtc).ToArrayAsync();
    }
    public async Task RevokeOwnAsync(ClaimsPrincipal actor, Guid sessionId)
    {
        var scope = await access.ResolveAsync(actor) ?? throw new UnauthorizedAccessException("Sesión inválida.");
        await using var db = await factory.CreateDbContextAsync();
        var n = await db.UserSessions.Where(x => x.Id == sessionId && x.UserId == scope.UserId && x.RevokedAtUtc == null)
            .ExecuteUpdateAsync(x => x.SetProperty(s => s.RevokedAtUtc, DateTimeOffset.UtcNow));
        if (n == 0) throw new UnauthorizedAccessException("La sesión no pertenece al usuario.");
    }
    public async Task PasswordChangedAsync(ApplicationUser user)
    {
        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.UserSessions.Where(s => s.UserId == user.Id && s.RevokedAtUtc == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, DateTimeOffset.UtcNow));
        if (user.TenantId is { } tenantId)
        {
            db.ScopeTenantId = tenantId;
            db.AuditEvents.Add(new() { TenantId = tenantId, ActorId = user.Id, Action = "Contraseña modificada y sesiones revocadas" });
        }
        else db.HostAuditEvents.Add(new() { ActorId = user.Id, Action = "Contraseña modificada y sesiones revocadas" });
        await db.SaveChangesAsync(); await tx.CommitAsync();
    }
}
