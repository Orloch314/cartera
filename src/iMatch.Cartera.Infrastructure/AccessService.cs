using System.Security.Claims;
using iMatch.Cartera.Core;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace iMatch.Cartera.Infrastructure;

public sealed class AccessService(IDbContextFactory<ApplicationDbContext> factory)
{
    public const string SessionClaim = "cartera.session";
    public const string TenantClaim = "cartera.tenant";
    public async Task<AccessScope?> ResolveAsync(ClaimsPrincipal principal, CancellationToken ct = default)
    {
        if (principal.Identity?.IsAuthenticated != true ||
            !Guid.TryParse(principal.FindFirstValue(SessionClaim), out var sessionId)) return null;
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        await using var db = await factory.CreateDbContextAsync(ct);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == userId, ct);
        if (user is null || !user.IsActive || user.SecurityStamp != principal.FindFirstValue("AspNet.Identity.SecurityStamp")) return null;
        if (!await db.UserSessions.AnyAsync(x => x.Id == sessionId && x.UserId == user.Id && x.RevokedAtUtc == null && x.ExpiresAtUtc > DateTimeOffset.UtcNow, ct)) return null;
        var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == user.Id select r.Name!).ToArrayAsync(ct);
        if (user.TenantId is { } tenantId)
        {
            if (principal.FindFirstValue(TenantClaim) != tenantId.ToString() || roles.Contains(AppRoles.HostAdministrator) ||
                !await db.Tenants.AnyAsync(x => x.Id == tenantId && x.IsEnabled, ct)) return null;
        }
        else if (!roles.Contains(AppRoles.HostAdministrator) || principal.HasClaim(x => x.Type == TenantClaim)) return null;
        return new(user.Id, user.TenantId, user.DisplayName, roles);
    }
    public async Task<AccessScope> RequireAsync(ClaimsPrincipal actor, string permission, CancellationToken ct = default)
    {
        var scope = await ResolveAsync(actor, ct);
        if (scope is null || !scope.Allows(permission)) throw new UnauthorizedAccessException("No tiene permiso para realizar esta operación.");
        return scope;
    }
    public async Task<ApplicationDbContext> OpenTenantAsync(ClaimsPrincipal actor, string permission, CancellationToken ct = default)
    {
        var scope = await RequireAsync(actor, permission, ct);
        if (scope.TenantId is null) throw new UnauthorizedAccessException("Esta operación requiere un tenant activo.");
        var db = await factory.CreateDbContextAsync(ct);
        db.ScopeTenantId = scope.TenantId;
        return db;
    }
}

public sealed class TenantClaimsFactory(UserManager<ApplicationUser> users, RoleManager<IdentityRole> roles,
    Microsoft.Extensions.Options.IOptions<IdentityOptions> options) : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>(users, roles, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        if (user.TenantId is { } id) identity.AddClaim(new(AccessService.TenantClaim, id.ToString()));
        return identity;
    }
}

public sealed class ActiveSignInManager(UserManager<ApplicationUser> users, Microsoft.AspNetCore.Http.IHttpContextAccessor accessor,
    IUserClaimsPrincipalFactory<ApplicationUser> claims, Microsoft.Extensions.Options.IOptions<IdentityOptions> options,
    Microsoft.Extensions.Logging.ILogger<SignInManager<ApplicationUser>> logger,
    Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider schemes, IUserConfirmation<ApplicationUser> confirmation,
    IDbContextFactory<ApplicationDbContext> factory)
    : SignInManager<ApplicationUser>(users, accessor, claims, options, logger, schemes, confirmation)
{
    public override async Task<bool> CanSignInAsync(ApplicationUser user)
    {
        if (!user.IsActive || !await base.CanSignInAsync(user)) return false;
        await using var db = await factory.CreateDbContextAsync();
        var isHost = await UserManager.IsInRoleAsync(user, AppRoles.HostAdministrator);
        return user.TenantId is { } id ? !isHost && await db.Tenants.AnyAsync(t => t.Id == id && t.IsEnabled) : isHost;
    }
}
