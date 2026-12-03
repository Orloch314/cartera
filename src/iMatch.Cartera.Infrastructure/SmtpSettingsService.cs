using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using iMatch.Cartera.Core;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using MimeKit;

namespace iMatch.Cartera.Infrastructure;

// Modelo, protección y transporte adaptados de iMatch/SmtpSettingsService.
public sealed class SmtpSettingsModel
{
    [Required(ErrorMessage = "Indique el servidor SMTP."), MaxLength(255)] public string Host { get; set; } = "";
    [Range(1, 65535, ErrorMessage = "Puerto SMTP inválido.")] public int Port { get; set; } = 587;
    public string SecurityMode { get; set; } = "StartTls";
    [MaxLength(255)] public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    [Required(ErrorMessage = "Indique el remitente."), EmailAddress(ErrorMessage = "Correo del remitente inválido.")] public string FromAddress { get; set; } = "";
    [Required(ErrorMessage = "Indique el nombre del remitente."), MaxLength(160)] public string FromName { get; set; } = "iMatch CARTERA";
    public bool HasStoredPassword { get; set; }
}
public sealed class SmtpSettingsService(AccessService access, IDataProtectionProvider protection,
    IDbContextFactory<ApplicationDbContext> factory, IConfiguration configuration, IHostEnvironment environment)
{
    private IDataProtector Protector(Guid id) => protection.CreateProtector("iMatch.Cartera.SmtpPassword.v1", id.ToString());
    public async Task<SmtpSettingsModel> LoadAsync(ClaimsPrincipal actor)
    {
        await using var db = await access.OpenTenantAsync(actor, AppPermissions.Smtp);
        var c = await db.SmtpConfigurations.AsNoTracking().SingleOrDefaultAsync();
        return c is null ? new() : new() { Host = c.Host, Port = c.Port, SecurityMode = c.SecurityMode, Username = c.Username,
            FromAddress = c.FromAddress, FromName = c.FromName, HasStoredPassword = c.ProtectedPassword.Length > 0 };
    }
    public async Task SaveAsync(ClaimsPrincipal actor, SmtpSettingsModel model)
    {
        Validate(model);
        var caller = await access.RequireAsync(actor, AppPermissions.Smtp);
        await using var db = await access.OpenTenantAsync(actor, AppPermissions.Smtp);
        var c = await db.SmtpConfigurations.SingleOrDefaultAsync();
        if (c is null) { c = new() { TenantId = caller.TenantId!.Value }; db.SmtpConfigurations.Add(c); }
        c.Host = model.Host.Trim(); c.Port = model.Port; c.SecurityMode = model.SecurityMode;
        c.Username = model.Username.Trim(); c.FromAddress = model.FromAddress.Trim(); c.FromName = model.FromName.Trim();
        if (model.Password.Length > 0) c.ProtectedPassword = Protector(c.TenantId).Protect(model.Password);
        c.UpdatedAtUtc = DateTimeOffset.UtcNow;
        db.AuditEvents.Add(new() { TenantId = c.TenantId, ActorId = caller.UserId, Action = "Configuración SMTP modificada" });
        await db.SaveChangesAsync();
        model.Password = ""; model.HasStoredPassword = c.ProtectedPassword.Length > 0;
    }
    public async Task SendTestAsync(ClaimsPrincipal actor)
    {
        var caller = await access.RequireAsync(actor, AppPermissions.Smtp);
        await using var db = await access.OpenTenantAsync(actor, AppPermissions.Smtp);
        var c = await db.SmtpConfigurations.AsNoTracking().SingleOrDefaultAsync() ?? throw new ValidationException("Guarde primero la configuración SMTP.");
        await SendForAccountAsync(caller.TenantId, c.FromAddress, "Prueba de iMatch CARTERA", "<p>La configuración SMTP funciona correctamente.</p>");
        db.AuditEvents.Add(new() { TenantId = c.TenantId, ActorId = caller.UserId, Action = "Prueba SMTP enviada" });
        await db.SaveChangesAsync();
    }
    // Identity determina el tenant desde el usuario persistido, nunca desde un parámetro de URL.
    public async Task SendForAccountAsync(Guid? tenantId, string recipient, string subject, string htmlBody)
    {
        SmtpSettingsModel model;
        if (tenantId is { } id)
        {
            await using var db = await factory.CreateDbContextAsync(); db.ScopeTenantId = id;
            if (!await db.Tenants.AnyAsync(t => t.Id == id && t.IsEnabled)) throw new ValidationException("Tenant inactivo.");
            var c = await db.SmtpConfigurations.AsNoTracking().SingleOrDefaultAsync() ?? throw new ValidationException("SMTP no configurado.");
            model = new() { Host = c.Host, Port = c.Port, SecurityMode = c.SecurityMode, Username = c.Username,
                FromAddress = c.FromAddress, FromName = c.FromName,
                Password = c.ProtectedPassword.Length == 0 ? "" : Protector(id).Unprotect(c.ProtectedPassword) };
        }
        else model = configuration.GetSection("Smtp").Get<SmtpSettingsModel>() ?? new();
        Validate(model);
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(model.FromName, model.FromAddress));
        message.To.Add(MailboxAddress.Parse(recipient)); message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();
        using var client = new SmtpClient { Timeout = 15000 };
        var mode = model.SecurityMode switch { "StartTls" => SecureSocketOptions.StartTls, "SslOnConnect" => SecureSocketOptions.SslOnConnect, _ => SecureSocketOptions.None };
        await client.ConnectAsync(model.Host, model.Port, mode);
        if (!string.IsNullOrWhiteSpace(model.Username)) await client.AuthenticateAsync(model.Username, model.Password);
        await client.SendAsync(message); await client.DisconnectAsync(true);
    }
    private void Validate(SmtpSettingsModel model)
    {
        Validator.ValidateObject(model, new ValidationContext(model), true);
        if (model.SecurityMode is not ("StartTls" or "SslOnConnect" or "None") || (model.SecurityMode == "None" && !environment.IsDevelopment()))
            throw new ValidationException("SMTP requiere TLS; el modo sin cifrado solo se permite en desarrollo.");
    }
}
