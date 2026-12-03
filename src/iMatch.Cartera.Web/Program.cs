using System.Globalization;
using System.Net;
using iMatch.Cartera.Core;
using iMatch.Cartera.Infrastructure;
using iMatch.Cartera.Web.Components;
using iMatch.Cartera.Web.Components.Account;
using iMatch.Cartera.Web.Data;
using iMatch.Cartera.Web.Security;
using iMatch.Cartera.Web.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args.Where(a => a is not ("--migrate" or "--bootstrap")).ToArray());
var culture = CultureInfo.GetCultureInfo("es-PY");
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState(); builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();
builder.Services.AddScoped<IdentityRedirectManager>();
var migrationMode = args.Contains("--migrate");
var connection = builder.Configuration.GetConnectionString(migrationMode ? "MigrationConnection" : "DefaultConnection")
    ?? throw new InvalidOperationException("Configure la conexión PostgreSQL mediante variables de entorno o User Secrets.");
builder.Services.AddDbContextFactory<ApplicationDbContext>(o => o.UseNpgsql(connection, p => p.MigrationsHistoryTable("__EFMigrationsHistory", "cartera")));
builder.Services.AddAuthentication(o => { o.DefaultScheme = IdentityConstants.ApplicationScheme; o.DefaultSignInScheme = IdentityConstants.ExternalScheme; }).AddIdentityCookies();
builder.Services.AddIdentityCore<ApplicationUser>(o =>
{
    o.User.RequireUniqueEmail = true; o.SignIn.RequireConfirmedEmail = true;
    o.Password.RequiredLength = 12; o.Password.RequireDigit = true; o.Password.RequireUppercase = true;
    o.Password.RequireLowercase = true; o.Password.RequireNonAlphanumeric = true;
    o.Lockout.MaxFailedAccessAttempts = 5; o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    o.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
}).AddRoles<IdentityRole>().AddErrorDescriber<SpanishIdentityErrorDescriber>()
    .AddEntityFrameworkStores<ApplicationDbContext>().AddSignInManager<ActiveSignInManager>().AddDefaultTokenProviders()
    .AddClaimsPrincipalFactory<TenantClaimsFactory>();
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromSeconds(15));
builder.Services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(1));
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.Name = "__Host-iMatch.Cartera"; o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Cookie.HttpOnly = true; o.Cookie.SameSite = SameSiteMode.Strict;
    o.LoginPath = "/Account/Login"; o.AccessDeniedPath = "/Account/AccessDenied";
    o.ExpireTimeSpan = TimeSpan.FromMinutes(30); o.SlidingExpiration = true;
    o.Events.OnSigningIn = c => c.HttpContext.RequestServices.GetRequiredService<SessionService>().SigningInAsync(c);
    o.Events.OnValidatePrincipal = c => c.HttpContext.RequestServices.GetRequiredService<SessionService>().ValidateAsync(c);
    o.Events.OnRedirectToLogin = c => { if (c.Request.Path.StartsWithSegments("/api")) c.Response.StatusCode = 401; else c.Response.Redirect(c.RedirectUri); return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { if (c.Request.Path.StartsWithSegments("/api")) c.Response.StatusCode = 403; else c.Response.Redirect(c.RedirectUri); return Task.CompletedTask; };
});
builder.Services.AddAntiforgery(o =>
{
    o.Cookie.Name = "__Host-iMatch.Cartera.Antiforgery"; o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Cookie.HttpOnly = true; o.Cookie.SameSite = SameSiteMode.Strict; o.HeaderName = "X-CSRF-TOKEN";
});
builder.Services.AddAuthorization(o =>
{
    foreach (var permission in AppPermissions.All) o.AddPolicy(permission, p => p.RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(permission)));
});
builder.Services.AddScoped<IAuthorizationHandler, PermissionHandler>();
builder.Services.AddScoped<AccessService>(); builder.Services.AddScoped<SessionService>();
builder.Services.AddScoped<AdministrationService>(); builder.Services.AddScoped<TenantStorage>();
builder.Services.AddScoped<ConfigurationService>(); builder.Services.AddScoped<MovementImportService>();
builder.Services.AddScoped<ReconciliationService>();
builder.Services.AddScoped<ClosingService>();builder.Services.AddScoped<SnapshotExportService>();
builder.Services.AddScoped<SmtpSettingsService>(); builder.Services.AddScoped<IEmailSender<ApplicationUser>, ApplicationEmailSender>();
var keyPath = Path.GetFullPath(builder.Configuration["DataProtection:KeyPath"] ?? "storage/keys");
builder.Services.AddDataProtection().SetApplicationName("iMatch.Cartera").PersistKeysToFileSystem(new DirectoryInfo(keyPath));
builder.Services.AddHsts(o => { o.MaxAge = TimeSpan.FromDays(365); o.IncludeSubDomains = true; });

var app = builder.Build();
if (migrationMode)
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    if (!db.Database.GetMigrations().Any()) throw new InvalidOperationException("La migración inicial aún no está generada. No se modificó el esquema.");
    await db.Database.MigrateAsync();
    Console.WriteLine("Migraciones de iMatch CARTERA aplicadas."); return;
}
if (args.Contains("--bootstrap")) { await Bootstrap.RunAsync(app.Services, app.Configuration); return; }
var forwarded = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
forwarded.KnownProxies.Add(IPAddress.Loopback); forwarded.KnownProxies.Add(IPAddress.IPv6Loopback);
app.UseForwardedHeaders(forwarded);
if (!app.Environment.IsDevelopment()) { app.UseExceptionHandler("/Error"); app.UseHsts(); }
app.UseSecurityHeaders(); app.UseHttpsRedirection();
app.UseAuthentication(); app.UseAuthorization(); app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode(o => o.ContentSecurityFrameAncestorsPolicy = null);
app.MapPost("/Account/Logout", async (HttpContext http, SignInManager<ApplicationUser> signIn, SessionService sessions, IAntiforgery csrf) =>
{
    if (!await csrf.IsRequestValidAsync(http)) return Results.BadRequest("La validación de la solicitud no es válida.");
    await sessions.RevokeCurrentAsync(http.User); await signIn.SignOutAsync();
    return Results.LocalRedirect("/Account/Login");
}).RequireAuthorization();
app.MapGet("/health", () => Results.Ok(new { estado = "disponible" }));
app.MapGet("/api/session", async (HttpContext h, AccessService a, IAntiforgery csrf) =>
{
    var scope = await a.ResolveAsync(h.User);
    return scope is null ? Results.Unauthorized() : Results.Ok(new { scope.UserId, scope.TenantId, csrf = csrf.GetAndStoreTokens(h).RequestToken });
}).RequireAuthorization();
app.MapGet("/api/tenant/settings", async (HttpContext h, AdministrationService admin) => Results.Ok(await admin.GetSettingsAsync(h.User))).RequireAuthorization(AppPermissions.Settings);
app.MapPut("/api/tenant/settings", async (HttpContext h, SettingsRequest input, IAntiforgery csrf, AdministrationService admin) =>
{
    if (!await csrf.IsRequestValidAsync(h)) return Results.BadRequest("La validación de la solicitud no es válida.");
    await admin.SaveSettingsAsync(h.User, input.DisplayName, input.TimeZone); return Results.NoContent();
}).RequireAuthorization(AppPermissions.Settings);
app.MapGet("/api/tenant/users", async (HttpContext h, AdministrationService admin) => Results.Ok(await admin.ListUsersAsync(h.User))).RequireAuthorization(AppPermissions.Users);
app.MapGet("/api/host/tenants", async (HttpContext h, AdministrationService admin) => Results.Ok(await admin.ListTenantsAsync(h.User))).RequireAuthorization(AppPermissions.Host);
app.MapGet("/api/imports/{relation:guid}/{file:guid}/original", async (HttpContext h, Guid relation, Guid file, MovementImportService imports) =>
{
    try { var original = await imports.OriginalAsync(h.User, relation, file); return Results.File(original.Path, "application/octet-stream", original.Name); }
    catch (UnauthorizedAccessException) { return Results.NotFound(); }
}).RequireAuthorization(AppPermissions.Results);
app.MapGet("/api/preliminary/{relation:guid}/{draft:guid}/manual-original/{review:guid}",async(HttpContext h,Guid relation,Guid draft,Guid review,ReconciliationService service)=>
{try{var original=await service.ManualOriginalAsync(h.User,relation,draft,review);return Results.File(original.Path,"application/octet-stream",original.Name);}catch(UnauthorizedAccessException){return Results.NotFound();}}).RequireAuthorization(AppPermissions.Results);
app.MapGet("/api/settlement/{relation:guid}/artifact/{artifact:guid}",async(HttpContext h,Guid relation,Guid artifact,SnapshotExportService exports)=>
{try{var file=await exports.DownloadAsync(h.User,relation,artifact);return Results.File(file.Path,"application/octet-stream",file.Name);}catch(UnauthorizedAccessException){return Results.NotFound();}catch(System.ComponentModel.DataAnnotations.ValidationException e){return Results.Conflict(new{error=e.Message});}}).RequireAuthorization(AppPermissions.Results);
app.MapGet("/api/configuration/{relation:guid}/{version:guid}/catalog/{catalog}", async (HttpContext h, Guid relation, Guid version, string catalog, AccessService access, ConfigurationService configuration) =>
{
    try { await access.RequireAsync(h.User, AppPermissions.Settings); var v=await configuration.VersionAsync(h.User,relation,version); var csv=ConfigurationService.ExportCatalog(RelationConfiguration.FromJson(v.ConfigurationJson),catalog); return Results.File(System.Text.Encoding.UTF8.GetBytes(csv),"text/csv; charset=utf-8","configuracion.csv"); }
    catch (UnauthorizedAccessException) { return Results.NotFound(); }
    catch (System.ComponentModel.DataAnnotations.ValidationException e) { return Results.BadRequest(e.Message); }
}).RequireAuthorization(AppPermissions.Settings);
app.Run();

public sealed record SettingsRequest(string DisplayName, string TimeZone);
public partial class Program;
