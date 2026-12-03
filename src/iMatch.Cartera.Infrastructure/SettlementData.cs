using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using iMatch.Cartera.Core;
using Microsoft.EntityFrameworkCore;
namespace iMatch.Cartera.Infrastructure;

internal static class SettlementData
{
    internal static T Read<T>(string value)=>JsonSerializer.Deserialize<T>(value)??throw new ValidationException("Datos históricos incompletos.");
    internal static Guid[] Inputs(PreliminaryRevision r)
    {
        using var document=JsonDocument.Parse(r.InputFilesJson);
        var value=document.RootElement;
        if(value.ValueKind==JsonValueKind.Array)return value.Deserialize<Guid[]>()!;
        // Npgsql inferred {} for the additive non-null jsonb column on legacy rows.
        // Keep the old immutable rows intact; [] still means explicitly carry-only.
        if(value.ValueKind==JsonValueKind.Null||value.ValueKind==JsonValueKind.Object&&!value.EnumerateObject().Any())
            return Read<FileEvidence[]>(r.FilesJson).Where(x=>!x.CarrySource).Select(x=>x.Id).ToArray();
        throw new ValidationException("Las entradas históricas no tienen un formato reconocido.");
    }
    internal static async Task<(Guid? Id,long Generation)> Position(ApplicationDbContext db,Guid relation)
    {var p=await db.RelationPositions.AsNoTracking().SingleOrDefaultAsync(x=>x.RelationId==relation);return(p?.SnapshotId,p?.Generation??0);}
    internal static async Task Writable(ApplicationDbContext db,Guid relation,Guid draft)
    {var p=await db.SettlementProcesses.AsNoTracking().SingleOrDefaultAsync(x=>x.DraftId==draft&&x.RelationId==relation);if(p?.State is "Confirmed" or "Annulled")throw new ValidationException(p.State=="Confirmed"?"El cierre confirmado es de solo lectura.":"Use Reprocesar para crear una revisión de la conciliación anulada.");}
    internal static async Task Saved(ApplicationDbContext db,ClaimsPrincipal actor,PreliminaryRevision revision)
    {
        var pending=await db.SettlementAuthorizations.Where(x=>x.DraftId==revision.DraftId&&x.RelationId==revision.RelationId&&x.State=="Pending").ToArrayAsync();
        foreach(var request in pending){request.State="Invalidated";request.DecidedAtUtc=DateTimeOffset.UtcNow;request.DecidedBy=ConfigurationService.Id(actor);request.DecisionReason="Cambió la revisión preliminar.";ConfigurationService.Audit(db,actor,"settlement.authorization.invalidated",request.Id.ToString());}
        var p=await db.SettlementProcesses.SingleOrDefaultAsync(x=>x.DraftId==revision.DraftId&&x.RelationId==revision.RelationId);
        if(p==null){p=new(){TenantId=revision.TenantId,RelationId=revision.RelationId,DraftId=revision.DraftId};db.Add(p);}
        p.RevisionId=revision.Id;p.ControlRevision=0;p.State=revision.State=="Valid"?"Preliminary":"Failed";p.DifferenceTreatment="";p.SnapshotId=null;
    }
}
