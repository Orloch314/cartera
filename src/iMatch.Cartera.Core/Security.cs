namespace iMatch.Cartera.Core;

public static class AppRoles
{
    public const string HostAdministrator = "HostAdministrator";
    public const string TenantAdministrator = "TenantAdministrator";
    public const string Operator = "Operator";
    public const string Approver = "Approver";
    public const string Auditor = "Auditor";
    public static readonly string[] TenantRoles = [TenantAdministrator, Operator, Approver, Auditor];
    public static readonly string[] All = [HostAdministrator, .. TenantRoles];
    public static string Label(string role) => role switch
    {
        HostAdministrator => "Administrador general", TenantAdministrator => "Admin Tenant",
        Operator => "Operador", Approver => "Autorizador", Auditor => "Auditor", _ => role
    };
}

public static class AppPermissions
{
    public const string Host = "host.manage";
    public const string Users = "tenant.users";
    public const string Settings = "tenant.settings";
    public const string Smtp = "tenant.smtp";
    public const string Workspace = "tenant.workspace";
    public const string Audit = "tenant.audit";
    public const string Imports = "tenant.imports";
    public const string Reconcile="tenant.reconcile";
    public const string Results="tenant.results",Confirm="tenant.confirm",Authorize="tenant.authorize",Adjust="tenant.adjust",Reverse="tenant.reverse",Export="tenant.export";
    public static readonly string[] All = [Host, Users, Settings, Smtp, Workspace, Audit, Imports, Reconcile,Results,Confirm,Authorize,Adjust,Reverse,Export];
    public static bool Granted(IEnumerable<string> roles, string permission) => roles.Any(role => role switch
    {
        AppRoles.HostAdministrator => permission == Host,
        AppRoles.TenantAdministrator => permission != Host && All.Contains(permission),
        AppRoles.Operator => permission is Workspace or Imports or Reconcile or Results or Confirm or Reverse or Export,
        AppRoles.Approver => permission is Workspace or Audit or Results or Authorize or Export,
        AppRoles.Auditor => permission is Workspace or Audit or Results,
        _ => false
    });
}

public interface ITenantOwned { Guid TenantId { get; set; } }
public sealed record AccessScope(string UserId, Guid? TenantId, string DisplayName, string[] Roles)
{
    public bool Allows(string permission) => AppPermissions.Granted(Roles, permission);
}
