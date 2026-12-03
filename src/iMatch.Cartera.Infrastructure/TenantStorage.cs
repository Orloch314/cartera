using System.Security.Claims;
using iMatch.Cartera.Core;
using Microsoft.Extensions.Configuration;

namespace iMatch.Cartera.Infrastructure;

public sealed class TenantStorage(IConfiguration config, AccessService access)
{
    public async Task<string> GetDirectoryAsync(ClaimsPrincipal actor)
    {
        var scope = await access.RequireAsync(actor, AppPermissions.Workspace);
        if (scope.TenantId is null) throw new UnauthorizedAccessException("Tenant requerido.");
        var root = Path.GetFullPath(config["Storage:Root"] ?? "storage");
        var path = Path.Combine(root, "tenants", scope.TenantId.Value.ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
