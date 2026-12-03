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
    public static readonly string[] All = [Host, Users, Settings, Smtp, Workspace, Audit, Imports, Reconcile];
    public static bool Granted(IEnumerable<string> roles, string permission) => roles.Any(role => role switch
    {
        AppRoles.HostAdministrator => permission == Host,
        AppRoles.TenantAdministrator => permission != Host && All.Contains(permission),
        AppRoles.Operator => permission is Workspace or Imports or Reconcile,
        AppRoles.Approver => permission is Workspace or Audit,
        AppRoles.Auditor => permission == Audit,
        _ => false
    });
}

public interface ITenantOwned { Guid TenantId { get; set; } }
public sealed record AccessScope(string UserId, Guid? TenantId, string DisplayName, string[] Roles)
{
    public bool Allows(string permission) => AppPermissions.Granted(Roles, permission);
}
