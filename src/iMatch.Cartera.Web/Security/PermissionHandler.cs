using iMatch.Cartera.Infrastructure;
using Microsoft.AspNetCore.Authorization;
namespace iMatch.Cartera.Web.Security;
public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;
public sealed class PermissionHandler(AccessService access) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var scope = await access.ResolveAsync(context.User);
        if (scope?.Allows(requirement.Permission) == true) context.Succeed(requirement);
    }
}
