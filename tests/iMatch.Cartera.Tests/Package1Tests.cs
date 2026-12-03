using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.RegularExpressions;
using iMatch.Cartera.Core;
using iMatch.Cartera.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace iMatch.Cartera.Tests;

[CollectionDefinition("PostgreSQL", DisableParallelization = true)]
public sealed class DatabaseCollection : ICollectionFixture<PackageFixture>;

public sealed class PackageFixture : IAsyncLifetime
{
    public WebApplicationFactory<Program> App = default!;
    public ClaimsPrincipal Host = default!, AdminA = default!, AdminB = default!, OperatorA = default!;
    public Guid TenantA, TenantB;
    public string UserB = "", EmailA = "", EmailB = "", OperatorEmail = "", HostEmail = "";
    public readonly string Password = "Sintetica!" + Guid.NewGuid().ToString("N");
    public string MigrationConnection = "";
    public string AppConnection = "";
    public async Task InitializeAsync()
    {
        MigrationConnection = Environment.GetEnvironmentVariable("CARTERA_TEST_CONNECTION") ?? throw new InvalidOperationException("Ejecute tools/Test-Local.ps1 con PostgreSQL de pruebas.");
        AppConnection = Environment.GetEnvironmentVariable("CARTERA_TEST_APP_CONNECTION") ?? throw new InvalidOperationException("Falta conexión de aplicación de pruebas.");
        if (new NpgsqlConnectionStringBuilder(MigrationConnection).Database != "imatch_cartera_tests") throw new InvalidOperationException("Solo se permite la base sintética imatch_cartera_tests.");
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", AppConnection);
        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Development");
        Environment.SetEnvironmentVariable("PublicBaseUrl", "https://localhost");
        Environment.SetEnvironmentVariable("DataProtection__KeyPath", Path.Combine(AppContext.BaseDirectory, "test-keys"));
        Environment.SetEnvironmentVariable("Storage__Root", Path.Combine(AppContext.BaseDirectory, "test-storage"));
        await using (var db = MigrationDb()) await db.Database.MigrateAsync();
        App = new WebApplicationFactory<Program>();
        await using var scope = App.Services.CreateAsyncScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in AppRoles.All) if (!await roles.RoleExistsAsync(role)) Ensure(await roles.CreateAsync(new(role)));
        var tag = Guid.NewGuid().ToString("N");
        HostEmail = $"host-{tag}@ejemplo.test";
        Host = await CreatePrincipalAsync(HostEmail, null, AppRoles.HostAdministrator);
        var admin = scope.ServiceProvider.GetRequiredService<AdministrationService>();
        EmailA = $"admin-a-{tag}@ejemplo.test"; EmailB = $"admin-b-{tag}@ejemplo.test";
        TenantA = await admin.CreateTenantAsync(Host, "Tenant sintético A " + tag, EmailA, Password);
        TenantB = await admin.CreateTenantAsync(Host, "Tenant sintético B " + tag, EmailB, Password);
        AdminA = await CreatePrincipalAsync(EmailA, TenantA, AppRoles.TenantAdministrator);
        AdminB = await CreatePrincipalAsync(EmailB, TenantB, AppRoles.TenantAdministrator);
        UserB = AdminB.FindFirstValue(ClaimTypes.NameIdentifier)!;
        OperatorEmail = $"operador-{tag}@ejemplo.test";
        await admin.CreateUserAsync(AdminA, "Operador sintético", OperatorEmail, Password, AppRoles.Operator);
        OperatorA = await CreatePrincipalAsync(OperatorEmail, TenantA, AppRoles.Operator);
    }
    public ApplicationDbContext MigrationDb() => new(DesignTimeDbContextFactory.CreateOptions(MigrationConnection));
    public async Task<ClaimsPrincipal> CreatePrincipalAsync(string email, Guid? tenant, string role)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new() { Email = email, UserName = email, EmailConfirmed = true, TenantId = tenant, DisplayName = "Usuario sintético" };
            Ensure(await users.CreateAsync(user, Password)); Ensure(await users.AddToRoleAsync(user, role));
        }
        var principal = await scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>().CreateAsync(user);
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var session = new UserSession { UserId = user.Id }; db.UserSessions.Add(session); await db.SaveChangesAsync();
        ((ClaimsIdentity)principal.Identity!).AddClaim(new(AccessService.SessionClaim, session.Id.ToString()));
        return principal;
    }
    public HttpClient Client() => App.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = true });
    public async Task<HttpClient> LoginAsync(string email, string? password = null)
    {
        var client = Client();
        var response = await PostFormAsync(client, "/Account/Login", "login", new() { ["Input.Email"] = email, ["Input.Password"] = password ?? Password, ["Input.RememberMe"] = "false" });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var session = await client.GetAsync("/api/session");
        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
        return client;
    }
    public static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string path, string handler, Dictionary<string,string> fields)
    {
        var html = await client.GetStringAsync(path);
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, "Debe haber token antiforgery en el formulario.");
        fields["__RequestVerificationToken"] = WebUtility.HtmlDecode(match.Groups[1].Value); fields["_handler"] = handler;
        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
    }
    private static void Ensure(IdentityResult r) { Assert.True(r.Succeeded, string.Join(";", r.Errors.Select(x=>x.Description))); }
    public Task DisposeAsync() { App.Dispose(); return Task.CompletedTask; }
}

[Collection("PostgreSQL")]
public sealed class Package1Tests(PackageFixture f)
{
    [Fact]
    public async Task RuntimeIdentityModelMatchesDesignTimeAndMigrations()
    {
        await using var scope = f.App.Services.CreateAsyncScope();
        await using var runtime = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        await using var design = f.MigrationDb();
        Assert.False(runtime.Database.HasPendingModelChanges());
        Assert.False(design.Database.HasPendingModelChanges());
        Assert.Contains(runtime.Model.GetEntityTypes(), e => e.GetTableName() == "AspNetUserPasskeys");
        Assert.Empty(await runtime.Database.GetPendingMigrationsAsync());
    }

    [Fact]
    public async Task TenantQueriesFailClosedAndScopeIsPerContext()
    {
        await using var scope = f.App.Services.CreateAsyncScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        await using var closed = await factory.CreateDbContextAsync();
        Assert.Empty(await closed.TenantSettings.ToArrayAsync());
        var access = scope.ServiceProvider.GetRequiredService<AccessService>();
        await using var a = await access.OpenTenantAsync(f.AdminA, AppPermissions.Settings);
        await using var b = await access.OpenTenantAsync(f.AdminB, AppPermissions.Settings);
        Assert.Equal(f.TenantA, (await a.TenantSettings.SingleAsync()).TenantId);
        Assert.Equal(f.TenantB, (await b.TenantSettings.SingleAsync()).TenantId);
        Assert.Equal(f.TenantA, (await a.TenantSettings.SingleAsync()).TenantId);
    }
    [Fact]
    public async Task CrossTenantInsertUpdateAndDeleteAreRejected()
    {
        await using var scope = f.App.Services.CreateAsyncScope();
        var access = scope.ServiceProvider.GetRequiredService<AccessService>();
        await using var db = await access.OpenTenantAsync(f.AdminA, AppPermissions.Settings);
        db.TenantSettings.Add(new() { TenantId = f.TenantB, DisplayName = "Intento cruzado" });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => db.SaveChangesAsync()); db.ChangeTracker.Clear();
        var foreign = new TenantSettings { TenantId=f.TenantB, DisplayName="Intento" }; db.Attach(foreign); db.Entry(foreign).Property(x=>x.DisplayName).IsModified=true;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>db.SaveChangesAsync()); db.ChangeTracker.Clear();
        db.TenantSettings.Remove(new() { TenantId=f.TenantB });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>db.SaveChangesAsync());
    }
    [Fact]
    public async Task TenantAdminCannotEditForeignUserOrAssignHostRole()
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var admin=scope.ServiceProvider.GetRequiredService<AdministrationService>();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>admin.UpdateUserAsync(f.AdminA,f.UserB,false,AppRoles.Operator));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>admin.CreateUserAsync(f.AdminA,"No permitido","rechazo@ejemplo.test",f.Password,AppRoles.HostAdministrator));
        var users=await admin.ListUsersAsync(f.AdminA); Assert.DoesNotContain(users,u=>u.Id==f.UserB);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>admin.ListTenantsAsync(f.AdminA));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>admin.GetSettingsAsync(f.OperatorA));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>admin.GetSettingsAsync(f.Host));
    }
    [Fact]
    public async Task TenantClaimTamperingDoesNotChangeScope()
    {
        var forged=new ClaimsPrincipal(new ClaimsIdentity(f.AdminA.Claims,"forged"));
        var identity=(ClaimsIdentity)forged.Identity!; identity.RemoveClaim(identity.FindFirst(AccessService.TenantClaim)!);
        identity.AddClaim(new(AccessService.TenantClaim,f.TenantB.ToString()));
        await using var scope=f.App.Services.CreateAsyncScope();
        Assert.Null(await scope.ServiceProvider.GetRequiredService<AccessService>().ResolveAsync(forged));
    }
    [Fact]
    public async Task StorageAndSmtpAreIsolatedAndSecretIsProtected()
    {
        await using var scope=f.App.Services.CreateAsyncScope(); var storage=scope.ServiceProvider.GetRequiredService<TenantStorage>();
        var a=await storage.GetDirectoryAsync(f.AdminA); var b=await storage.GetDirectoryAsync(f.AdminB);
        Assert.NotEqual(a,b); Assert.EndsWith(f.TenantA.ToString("N"),a); Assert.EndsWith(f.TenantB.ToString("N"),b);
        var smtp=scope.ServiceProvider.GetRequiredService<SmtpSettingsService>(); var secret="SmtpSintetico!"+Guid.NewGuid();
        await smtp.SaveAsync(f.AdminA,new() { Host="127.0.0.1", Port=2526, SecurityMode="None", FromAddress="prueba@ejemplo.test", Password=secret });
        var own=await smtp.LoadAsync(f.AdminA); var foreign=await smtp.LoadAsync(f.AdminB);
        Assert.True(own.HasStoredPassword); Assert.Empty(own.Password); Assert.Empty(foreign.Host);
        await using var db=await scope.ServiceProvider.GetRequiredService<AccessService>().OpenTenantAsync(f.AdminA,AppPermissions.Smtp);
        Assert.NotEqual(secret,(await db.SmtpConfigurations.SingleAsync()).ProtectedPassword);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>smtp.LoadAsync(f.OperatorA));
    }
    [Fact]
    public async Task DatabaseRuntimeRoleHasNoDdlOrClusterPrivileges()
    {
        await using var c=new NpgsqlConnection(f.AppConnection); await c.OpenAsync();
        await using var cmd=new NpgsqlCommand("SELECT rolsuper OR rolcreatedb OR rolcreaterole FROM pg_roles WHERE rolname=current_user",c);
        Assert.False((bool)(await cmd.ExecuteScalarAsync())!);
        await using var ddl=new NpgsqlCommand("CREATE TABLE cartera.forbidden_synthetic(id integer)",c);
        var error=await Assert.ThrowsAsync<PostgresException>(()=>ddl.ExecuteNonQueryAsync()); Assert.Equal("42501",error.SqlState);
    }
    [Fact]
    public async Task HttpLoginUsesSecureCookieAndEnforcesPoliciesAndCsrf()
    {
        using var anonymous=f.Client(); Assert.Equal(HttpStatusCode.Unauthorized,(await anonymous.GetAsync("/api/tenant/settings")).StatusCode);
        using var a=await f.LoginAsync(f.EmailA); using var b=await f.LoginAsync(f.EmailB);
        Assert.Equal(f.TenantA,(await a.GetFromJsonAsync<TenantSettings>("/api/tenant/settings"))!.TenantId);
        Assert.Equal(f.TenantB,(await b.GetFromJsonAsync<TenantSettings>("/api/tenant/settings"))!.TenantId);
        Assert.Equal(HttpStatusCode.Forbidden,(await a.GetAsync("/api/host/tenants")).StatusCode);
        var noCsrf=await a.PutAsJsonAsync("/api/tenant/settings",new { DisplayName="Sin token", TimeZone="America/Asuncion" });
        Assert.Equal(HttpStatusCode.BadRequest,noCsrf.StatusCode);
        using var op=await f.LoginAsync(f.OperatorEmail); Assert.Equal(HttpStatusCode.Forbidden,(await op.GetAsync("/api/tenant/users")).StatusCode);
        var login=f.Client(); var response=await PackageFixture.PostFormAsync(login,"/Account/Login","login",new(){["Input.Email"]=f.EmailA,["Input.Password"]=f.Password});
        var cookie=string.Join(";",response.Headers.GetValues("Set-Cookie")); Assert.Contains("secure",cookie,StringComparison.OrdinalIgnoreCase); Assert.Contains("httponly",cookie,StringComparison.OrdinalIgnoreCase); Assert.Contains("samesite=strict",cookie,StringComparison.OrdinalIgnoreCase);
        var page=await a.GetAsync("/tenant/usuarios"); Assert.Equal(HttpStatusCode.OK,page.StatusCode); Assert.Contains("Usuarios y permisos",await page.Content.ReadAsStringAsync());
    }
    [Fact]
    public async Task SessionRevocationAndTenantDisableInvalidateAccess()
    {
        var p=await f.CreatePrincipalAsync("sesion-"+Guid.NewGuid()+"@ejemplo.test",f.TenantA,AppRoles.Operator);
        await using var scope=f.App.Services.CreateAsyncScope(); var service=scope.ServiceProvider.GetRequiredService<SessionService>(); var access=scope.ServiceProvider.GetRequiredService<AccessService>();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.RevokeOwnAsync(f.AdminB,Guid.Parse(p.FindFirstValue(AccessService.SessionClaim)!)));
        await service.RevokeOwnAsync(p,Guid.Parse(p.FindFirstValue(AccessService.SessionClaim)!)); Assert.Null(await access.ResolveAsync(p));
        var admin=scope.ServiceProvider.GetRequiredService<AdministrationService>();
        var email="deshabilitado-"+Guid.NewGuid()+"@ejemplo.test"; var id=await admin.CreateTenantAsync(f.Host,"Tenant temporal",email,f.Password);
        var tenantUser=await f.CreatePrincipalAsync(email,id,AppRoles.TenantAdministrator);
        await admin.SetTenantEnabledAsync(f.Host,id,false); Assert.Null(await access.ResolveAsync(tenantUser));
        await admin.SetTenantEnabledAsync(f.Host,id,true); Assert.Null(await access.ResolveAsync(tenantUser));
    }
    [Fact]
    public async Task PasswordPolicyRecoveryTokenAndStampAreEffective()
    {
        await using var scope=f.App.Services.CreateAsyncScope(); var users=scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email="clave-"+Guid.NewGuid()+"@ejemplo.test"; var p=await f.CreatePrincipalAsync(email,f.TenantA,AppRoles.Operator); var user=(await users.FindByEmailAsync(email))!;
        Assert.False((await users.ChangePasswordAsync(user,f.Password,"corta")).Succeeded);
        Assert.False((await users.ResetPasswordAsync(user,"invalido",f.Password+"Cambio!")).Succeeded);
        var token=await users.GeneratePasswordResetTokenAsync(user); Assert.True((await users.ResetPasswordAsync(user,token,f.Password+"Cambio!")).Succeeded);
        Assert.False((await users.ResetPasswordAsync(user,token,f.Password+"Otro!")).Succeeded);
        Assert.Null(await scope.ServiceProvider.GetRequiredService<AccessService>().ResolveAsync(p));
    }
    [Fact]
    public async Task LoginLockoutPreventsFurtherAttempts()
    {
        await using var scope=f.App.Services.CreateAsyncScope(); var users=scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email="bloqueo-"+Guid.NewGuid()+"@ejemplo.test"; await f.CreatePrincipalAsync(email,f.TenantA,AppRoles.Operator);
        using var client=f.Client();
        for(var i=0;i<5;i++) await PackageFixture.PostFormAsync(client,"/Account/Login","login",new(){["Input.Email"]=email,["Input.Password"]="Incorrecta!"});
        Assert.True(await users.IsLockedOutAsync((await users.FindByEmailAsync(email))!));
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/session")).StatusCode);
    }
    [Fact]
    public async Task FailedTenantCreationRollsBackAndAuditIsScoped()
    {
        await using var scope=f.App.Services.CreateAsyncScope(); var admin=scope.ServiceProvider.GetRequiredService<AdministrationService>();
        var name="Rollback sintético "+Guid.NewGuid();
        await Assert.ThrowsAsync<System.ComponentModel.DataAnnotations.ValidationException>(()=>admin.CreateTenantAsync(f.Host,name,f.EmailA,f.Password));
        Assert.DoesNotContain(await admin.ListTenantsAsync(f.Host),t=>t.Name==name);
        var a=await admin.ListAuditAsync(f.AdminA); Assert.NotEmpty(a); Assert.All(a,e=>Assert.Equal(f.TenantA,e.TenantId));
        await using var db=await scope.ServiceProvider.GetRequiredService<AccessService>().OpenTenantAsync(f.AdminA,AppPermissions.Audit);
        var evt=await db.AuditEvents.FirstAsync(); evt.Action="alterado";
        await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());
    }
}
