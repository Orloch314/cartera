using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using iMatch.Cartera.Core;
using Microsoft.EntityFrameworkCore;

namespace iMatch.Cartera.Infrastructure;

public sealed class ConfigurationService(AccessService access)
{
    public async Task<FinancialParty[]> PartiesAsync(ClaimsPrincipal actor)
    { await using var db = await access.OpenTenantAsync(actor, AppPermissions.Workspace); return await db.FinancialParties.AsNoTracking().OrderBy(x => x.Name).ToArrayAsync(); }
    public async Task<Guid> SavePartyAsync(ClaimsPrincipal actor, Guid? id, PartyKind kind, string name, bool active)
    {
        await using var db = await access.OpenTenantAsync(actor, AppPermissions.Settings);
        name = name.Trim(); if (name.Length is < 1 or > 160 || !Enum.IsDefined(kind)) throw new ValidationException("Indique un nombre de hasta 160 caracteres y un tipo válido.");
        var p = id.HasValue ? await db.FinancialParties.SingleOrDefaultAsync(x => x.Id == id) ?? throw Denied() : new FinancialParty { TenantId = db.ScopeTenantId!.Value, Kind = kind };
        if (p.Kind != kind) throw new ValidationException("No se puede cambiar el tipo de una entidad existente.");
        if (await db.FinancialParties.AnyAsync(x => x.Id != p.Id && x.Kind == kind && x.Name == name)) throw new ValidationException("Ya existe ese nombre.");
        p.Name = name; p.Active = active; if (!id.HasValue) db.Add(p);
        Audit(db, actor, "configuration.party", p.Id.ToString()); await db.SaveChangesAsync(); return p.Id;
    }
    public async Task<ReconciliationRelation[]> RelationsAsync(ClaimsPrincipal actor)
    { await using var db = await access.OpenTenantAsync(actor, AppPermissions.Workspace); return await db.Relations.AsNoTracking().OrderBy(x => x.Name).ToArrayAsync(); }
    public async Task<Guid> CreateRelationAsync(ClaimsPrincipal actor, Guid entityId, Guid processorId, string currency, string name)
    {
        await using var db = await access.OpenTenantAsync(actor, AppPermissions.Settings);
        currency = currency.Trim().ToUpperInvariant(); name = name.Trim();
        if (currency.Length is < 1 or > 12 || currency.Any(c => !char.IsAsciiLetterOrDigit(c)) || name.Length is < 1 or > 160) throw new ValidationException("Indique nombre y código de moneda válidos.");
        if (!await db.FinancialParties.AnyAsync(x => x.Id == entityId && x.Kind == PartyKind.Entity && x.Active) || !await db.FinancialParties.AnyAsync(x => x.Id == processorId && x.Kind == PartyKind.Processor && x.Active)) throw Denied();
        if (await db.Relations.AnyAsync(x => x.EntityId == entityId && x.ProcessorId == processorId && x.Currency == currency)) throw new ValidationException("Ya existe la relación para esa moneda.");
        var r = new ReconciliationRelation { TenantId = db.ScopeTenantId!.Value, EntityId = entityId, ProcessorId = processorId, Currency = currency, Name = name }; db.Add(r);
        db.Add(new ConfigurationVersion { TenantId = r.TenantId, RelationId = r.Id, Number = 1, CreatedBy = Id(actor) });
        Audit(db, actor, "configuration.relation.created", r.Id.ToString()); await db.SaveChangesAsync(); return r.Id;
    }
    public async Task UpdateRelationAsync(ClaimsPrincipal actor, Guid relation, string name, bool active)
    { await using var db = await access.OpenTenantAsync(actor, AppPermissions.Settings); var r = await db.Relations.SingleOrDefaultAsync(x => x.Id == relation) ?? throw Denied(); if (string.IsNullOrWhiteSpace(name) || name.Length > 160) throw new ValidationException("Nombre inválido."); r.Name = name.Trim(); r.Active = active; Audit(db, actor, "configuration.relation.updated", r.Id.ToString()); await db.SaveChangesAsync(); }
    public async Task<ConfigurationVersion[]> VersionsAsync(ClaimsPrincipal actor, Guid relation)
    { await using var db = await access.OpenTenantAsync(actor, AppPermissions.Workspace); return await db.ConfigurationVersions.AsNoTracking().Where(x => x.RelationId == relation).OrderByDescending(x => x.Number).ToArrayAsync(); }
    public async Task<ConfigurationVersion> VersionAsync(ClaimsPrincipal actor, Guid relation, Guid version)
    { await using var db = await access.OpenTenantAsync(actor, AppPermissions.Workspace); return await db.ConfigurationVersions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == version && x.RelationId == relation) ?? throw Denied(); }
    public async Task SaveDraftAsync(ClaimsPrincipal actor, Guid relation, Guid version, int revision, RelationConfiguration config)
    {
        config.Validate(); await using var db = await access.OpenTenantAsync(actor, AppPermissions.Settings);
        var v = await db.ConfigurationVersions.SingleOrDefaultAsync(x => x.Id == version && x.RelationId == relation) ?? throw Denied();
        if (v.State != "Draft") throw new ValidationException("La versión publicada es inmutable. Cree una copia.");
        if (v.Revision != revision) throw new ValidationException("El borrador cambió en otra sesión. Recargue antes de guardar.");
        v.ConfigurationJson = config.ToJson(); v.Revision++; Audit(db, actor, "configuration.draft.saved", $"{relation}/{v.Number}");
        try { await db.SaveChangesAsync(); } catch (DbUpdateConcurrencyException) { throw new ValidationException("El borrador cambió en otra sesión. Recargue antes de guardar."); }
    }
    public async Task PublishAsync(ClaimsPrincipal actor, Guid relation, Guid version, int revision)
    {
        await using var db = await access.OpenTenantAsync(actor, AppPermissions.Settings);
        var v = await db.ConfigurationVersions.SingleOrDefaultAsync(x => x.Id == version && x.RelationId == relation) ?? throw Denied();
        if (v.State != "Draft" || v.Revision != revision) throw new ValidationException("Recargue el borrador vigente antes de publicar.");
        RelationConfiguration.FromJson(v.ConfigurationJson).Validate(); v.State = "Published"; v.PublishedBy = Id(actor); v.PublishedAtUtc = DateTimeOffset.UtcNow; v.Revision++;
        Audit(db, actor, "configuration.published", $"{relation}/{v.Number}");
        try { await db.SaveChangesAsync(); } catch (DbUpdateConcurrencyException) { throw new ValidationException("El borrador cambió en otra sesión."); }
    }
    public async Task<Guid> CopyAsync(ClaimsPrincipal actor, Guid relation, Guid version)
    {
        await using var db = await access.OpenTenantAsync(actor, AppPermissions.Settings); await using var tx = await db.Database.BeginTransactionAsync();
        var tenant = db.ScopeTenantId!.Value;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM cartera.\"Relations\" WHERE \"TenantId\"={tenant} AND \"Id\"={relation} FOR UPDATE");
        var source = await db.ConfigurationVersions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == version && x.RelationId == relation) ?? throw Denied();
        var v = new ConfigurationVersion { TenantId = tenant, RelationId = relation, Number = 1 + await db.ConfigurationVersions.Where(x => x.RelationId == relation).MaxAsync(x => x.Number), ConfigurationJson = source.ConfigurationJson, CreatedBy = Id(actor) };
        db.Add(v); Audit(db, actor, "configuration.copied", $"{relation}/{source.Number}->{v.Number}"); await db.SaveChangesAsync(); await tx.CommitAsync(); return v.Id;
    }
    public static void ImportCatalog(RelationConfiguration config, string catalog, string text, string delimiter = ";")
    {
        var rows = CsvFormat.Parse(text, delimiter); if (rows.Count < 1) throw new ValidationException("CSV vacío; se requiere cabecera.");
        if (catalog == "Correspondences")
        { if (rows[0].Length is < 2 or > 3) throw new ValidationException("Use descripción de procesadora, asiento de entidad y activo opcional."); foreach (var r in rows.Skip(1)) { if (r.Length is < 2 or > 3) throw new ValidationException("Fila de correspondencias inválida."); config.Correspondences.Add(new() { Processor = r[0], Entity = r[1], Active = r.Length == 2 || Active(r[2]) }); } }
        else
        { var list = Catalog(config, catalog); foreach (var r in rows.Skip(1)) { if (r.Length is < 1 or > 2) throw new ValidationException("Fila de cancelables inválida."); list.Add(new() { Description = r[0], Active = r.Length == 1 || Active(r[1]) }); } }
        config.Validate();
    }
    private static bool Active(string v) => v.ToLowerInvariant() switch { "true" or "1" or "activo" => true, "false" or "0" or "inactivo" => false, _ => throw new ValidationException("Estado CSV inválido.") };
    public static List<Cancelable> Catalog(RelationConfiguration config, string catalog) => catalog switch { "Entity" => config.EntityCancelables, "Processor" => config.ProcessorCancelables, _ => throw new ValidationException("Catálogo inválido.") };
    public static string ExportCatalog(RelationConfiguration c, string catalog, string delimiter = ";") => catalog == "Correspondences" ? CsvFormat.Write(new[] { new[] { "descripcion_procesadora", "asiento_entidad", "activo" } }.Concat(c.Correspondences.Select(x => new[] { x.Processor, x.Entity, x.Active.ToString().ToLowerInvariant() })), delimiter) : CsvFormat.Write(new[] { new[] { "descripcion", "activo" } }.Concat(Catalog(c, catalog).Select(x => new[] { x.Description, x.Active.ToString().ToLowerInvariant() })), delimiter);
    public static void Audit(ApplicationDbContext db, ClaimsPrincipal actor, string action, string detail) => db.AuditEvents.Add(new() { TenantId = db.ScopeTenantId!.Value, ActorId = Id(actor), Action = action, Detail = detail });
    internal static string Id(ClaimsPrincipal actor) => actor.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw Denied();
    internal static UnauthorizedAccessException Denied() => new("El recurso no pertenece al ámbito autorizado.");
}
