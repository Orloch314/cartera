using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using iMatch.Cartera.Core;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace iMatch.Cartera.Infrastructure;

public sealed record FileEvidence(Guid Id,string Name,string Sha256,ImportKind Kind,int RowCount,decimal? Opening,decimal? Closing,decimal Debits,decimal Credits,decimal? Computed,decimal? Difference,Guid ImportConfigurationId,bool CarrySource=false);
public sealed record PreliminarySummary(int CurrentCount,int PreviousCount,int AutomaticPairs,int EntityCancellationPairs,int ProcessorCancellationPairs,int PreGroups,int PostGroups,int PendingCount,bool Integrity,LedgerTotal[] Totals);
public sealed record PreliminaryView(ReconciliationDraft Draft,PreliminaryRevision Revision,FileEvidence[] Files,ManualInstruction[] Instructions,PreliminarySummary Summary,ManualConflict[] Conflicts,bool BalanceByClassification,bool IsLocked=false);
public sealed class MovementFilter
{
    public string Reference{get;set;}="";public string Description{get;set;}="";public string Nature{get;set;}="";public string State{get;set;}="";public string Classification{get;set;}="";
    public DateOnly? From{get;set;}public DateOnly? To{get;set;}public decimal? Amount{get;set;}public bool? Previous{get;set;}public string Sort{get;set;}="Date";
}
public sealed record MovementRow(NormalizedMovement Movement,string State,Guid? GroupId,string Classification,string Rule,bool Previous=false);
public sealed record MovementPage(MovementRow[] Rows,int Count);

public sealed class ReconciliationService(AccessService access,TenantStorage storage)
{
    private static T Read<T>(string json)=>JsonSerializer.Deserialize<T>(json)??throw new ValidationException("Datos preliminares incompletos.");
    private static string Json<T>(T value)=>JsonSerializer.Serialize(value);
    public async Task<ReconciliationDraft[]> DraftsAsync(ClaimsPrincipal actor,Guid relation)
    {await using var db=await access.OpenTenantAsync(actor,AppPermissions.Reconcile);return await db.ReconciliationDrafts.AsNoTracking().Where(x=>x.RelationId==relation).ToArrayAsync();}
    public async Task<ImportedFile[]> EligibleFilesAsync(ClaimsPrincipal actor,Guid relation,Guid period)
    {await using var db=await access.OpenTenantAsync(actor,AppPermissions.Reconcile);var(position,_)=await SettlementData.Position(db,relation);return await db.ImportedFiles.AsNoTracking().Where(x=>x.RelationId==relation&&x.Status=="Imported"&&((x.PeriodId==period&&(x.Kind==ImportKind.Entity||x.Kind==ImportKind.Processor))||(position==null&&(x.Kind==ImportKind.InitialEntity||x.Kind==ImportKind.InitialProcessor)))).OrderBy(x=>x.CreatedAtUtc).ToArrayAsync();}
    private static async Task<(ReconciliationDraft Head,PreliminaryRevision Revision)> Current(ApplicationDbContext db,Guid relation,Guid draft)
    {var head=await db.ReconciliationDrafts.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==draft&&x.RelationId==relation)??throw ConfigurationService.Denied();var revision=await db.PreliminaryRevisions.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==head.CurrentRevisionId&&x.RelationId==relation&&x.DraftId==draft&&x.State!="Building")??throw new ValidationException("El preliminar no tiene una revisión completa.");return(head,revision);}
    public async Task<PreliminaryView> GetAsync(ClaimsPrincipal actor,Guid relation,Guid draft)
    {
        await using var db=await access.OpenTenantAsync(actor,AppPermissions.Results);var(h,r)=await Current(db,relation,draft);var c=await db.ConfigurationVersions.AsNoTracking().SingleAsync(x=>x.Id==r.ConfigurationId&&x.RelationId==relation);var locked=await db.SettlementProcesses.AnyAsync(x=>x.DraftId==draft&&x.RelationId==relation&&(x.State=="Confirmed"||x.State=="Annulled"));
        return new(h,r,Read<FileEvidence[]>(r.FilesJson),Read<ManualInstruction[]>(r.InstructionsJson),Read<PreliminarySummary>(r.SummaryJson),Read<ManualConflict[]>(r.ConflictsJson),RelationConfiguration.FromJson(c.ConfigurationJson).BalanceByClassification,locked);
    }
    private sealed record Universe(EngineMovement[] Movements,RelationConfiguration Configuration,FileEvidence[] Files,double ReadMs,Guid? PreviousSnapshotId,long PositionGeneration,Guid[] Inputs);
    private static async Task<Universe> Load(ApplicationDbContext db,Guid relation,Guid period,Guid version,Guid[] files)
    {
        var timer=Stopwatch.StartNew();
        if(files.Length!=files.Distinct().Count())throw new ValidationException("Seleccione archivos de entrada sin duplicarlos.");
        var config=await db.ConfigurationVersions.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==version&&x.RelationId==relation&&x.State=="Published")??throw ConfigurationService.Denied();
        var evidence=await db.ImportedFiles.AsNoTracking().Where(x=>files.Contains(x.Id)&&x.RelationId==relation&&x.Status=="Imported"&&(x.PeriodId==period||x.Kind==ImportKind.InitialEntity||x.Kind==ImportKind.InitialProcessor)).ToArrayAsync();
        if(evidence.Length!=files.Length)throw ConfigurationService.Denied();
        var(position,generation)=await SettlementData.Position(db,relation);var selected=evidence.Where(x=>position==null||x.Kind is ImportKind.Entity or ImportKind.Processor).Select(x=>x.Id).ToArray();
        if(position==null){var ledger=await db.RelationPositions.AsNoTracking().SingleOrDefaultAsync(x=>x.RelationId==relation);var initial=ledger!=null?Read<Guid[]>(ledger.InitialFilesJson):await db.ImportedFiles.AsNoTracking().Where(x=>x.RelationId==relation&&x.Status=="Imported"&&(x.Kind==ImportKind.InitialEntity||x.Kind==ImportKind.InitialProcessor)).Select(x=>x.Id).ToArrayAsync();selected=selected.Concat(initial).Distinct().ToArray();}
        var rows=await (from m in db.Movements.AsNoTracking() join f in db.ImportedFiles on m.FileId equals f.Id where m.RelationId==relation&&selected.Contains(m.FileId) select new EngineMovement(m.Id,m.Side,m.Nature,m.StartDate,m.Description,m.Reference,m.Amount,f.Sha256,m.SourceRow,m.InitialPending)).ToListAsync();
        var carryFiles=Array.Empty<Guid>();
        if(position is {} previous)
        {
            var snapshot=await db.ClosingSnapshots.AsNoTracking().SingleAsync(x=>x.Id==previous&&x.RelationId==relation);
            var carry=await(from item in db.PreliminaryItems.AsNoTracking() join m in db.Movements.AsNoTracking() on item.MovementId equals m.Id join f in db.ImportedFiles on m.FileId equals f.Id where item.RevisionId==snapshot.RevisionId&&item.State=="Pending"&&item.RelationId==relation select new{Movement=new EngineMovement(m.Id,m.Side,m.Nature,m.StartDate,m.Description,m.Reference,m.Amount,f.Sha256,m.SourceRow,true),m.FileId}).ToArrayAsync();
            if(rows.Select(x=>x.Id).Intersect(carry.Select(x=>x.Movement.Id)).Any())throw new ValidationException("Un movimiento no puede entrar como actual y pendiente anterior a la vez.");rows.AddRange(carry.Select(x=>x.Movement));carryFiles=carry.Select(x=>x.FileId).Distinct().ToArray();
        }
        if(rows.Count==0&&selected.Length==0)throw new ValidationException("Seleccione archivos o una posición de pendientes disponible.");
        var all=selected.Concat(carryFiles).Distinct().ToArray();var sources=await db.ImportedFiles.AsNoTracking().Where(x=>all.Contains(x.Id)).ToArrayAsync();
        return new(rows.ToArray(),RelationConfiguration.FromJson(config.ConfigurationJson),sources.OrderBy(x=>x.Id).Select(x=>new FileEvidence(x.Id,x.OriginalName,x.Sha256,x.Kind,x.RowCount,x.OpeningBalance,x.ClosingBalance,x.Debits,x.Credits,x.ComputedClosing,x.BalanceDifference,x.VersionId,!selected.Contains(x.Id))).ToArray(),timer.Elapsed.TotalMilliseconds,position,generation,selected);
    }
    public async Task<Guid> CreateAsync(ClaimsPrincipal actor,Guid relation,Guid period,Guid version,Guid[] files)
    {
        await using var db=await access.OpenTenantAsync(actor,AppPermissions.Reconcile);if(!await db.Periods.AnyAsync(x=>x.Id==period&&x.RelationId==relation))throw ConfigurationService.Denied();
        var universe=await Load(db,relation,period,version,files);var result=ReconciliationEngine.Calculate(universe.Movements,version,universe.Configuration);
        var head=new ReconciliationDraft{TenantId=db.ScopeTenantId!.Value,RelationId=relation,PeriodId=period};await Persist(actor,db,head,null,version,universe,[],result,"preliminary.created");return head.Id;
    }
    public async Task RecalculateAsync(ClaimsPrincipal actor,Guid relation,Guid draft,int expected,Guid? version=null,Guid[]? files=null)
    {
        await using var db=await access.OpenTenantAsync(actor,AppPermissions.Reconcile);var(h,r)=await Current(db,relation,draft);CheckRevision(h,expected);
        var chosenVersion=version??r.ConfigurationId;var universe=await Load(db,relation,h.PeriodId,chosenVersion,files??SettlementData.Inputs(r));var plan=Read<ManualInstruction[]>(r.InstructionsJson);
        await Persist(actor,db,h,expected,chosenVersion,universe,plan,ReconciliationEngine.Calculate(universe.Movements,chosenVersion,universe.Configuration,plan),"preliminary.recalculated");
    }
    public async Task SaveGroupAsync(ClaimsPrincipal actor,Guid relation,Guid draft,int expected,ManualInstruction input)
    {
        await using var db=await access.OpenTenantAsync(actor,AppPermissions.Reconcile);var(h,r)=await Current(db,relation,draft);CheckRevision(h,expected);
        var universe=await Load(db,relation,h.PeriodId,r.ConfigurationId,SettlementData.Inputs(r));var plan=Read<List<ManualInstruction>>(r.InstructionsJson);
        input.SourceReviewId=plan.SingleOrDefault(x=>x.Id==input.Id)?.SourceReviewId;
        var group=ValidatedGroup(actor,input,r.ConfigurationId,universe.Movements,plan);plan.RemoveAll(x=>x.Id==group.Id);plan.Add(group);
        var result=ReconciliationEngine.Calculate(universe.Movements,r.ConfigurationId,universe.Configuration,plan);
        if(result.Conflicts.FirstOrDefault(x=>x.GroupId==group.Id) is {} conflict)throw new ValidationException(conflict.Message);
        await Persist(actor,db,h,expected,r.ConfigurationId,universe,plan.ToArray(),result,"preliminary.manual.saved");
    }
    private static ManualInstruction ValidatedGroup(ClaimsPrincipal actor,ManualInstruction input,Guid version,EngineMovement[] universe,IReadOnlyCollection<ManualInstruction> plan)
    {
        if(input.Stage is not("PRE" or "POST")||input.Members.Count is <2 or >5000||input.Observations.Length>2000||input.Classification.Length>160||input.Members.Any(x=>x.Classification.Length>160))throw new ValidationException("Revise etapa, clasificación, observaciones y selección (2–5000 IDs).");
        var ids=universe.Select(x=>x.Id).ToHashSet();if(input.Members.Any(x=>!ids.Contains(x.MovementId)))throw ConfigurationService.Denied();
        var selected=input.Members.Select(x=>x.MovementId).ToHashSet();
        if(selected.Count!=input.Members.Count||plan.Where(x=>x.Id!=input.Id).SelectMany(x=>x.Members).Any(x=>selected.Contains(x.MovementId)))throw new ValidationException("Hay IDs repetidos o utilizados en otros grupos manuales.");
        return new(){Id=input.Id==Guid.Empty?Guid.NewGuid():input.Id,Stage=input.Stage,Classification=input.Classification,Observations=input.Observations,Members=input.Members.ToList(),ActorId=ConfigurationService.Id(actor),CreatedAtUtc=DateTimeOffset.UtcNow,ConfigurationId=version,SourceReviewId=input.SourceReviewId};
    }
    public async Task RemoveGroupAsync(ClaimsPrincipal actor,Guid relation,Guid draft,int expected,Guid group)
    {
        await using var db=await access.OpenTenantAsync(actor,AppPermissions.Reconcile);var(h,r)=await Current(db,relation,draft);CheckRevision(h,expected);var plan=Read<List<ManualInstruction>>(r.InstructionsJson);if(plan.RemoveAll(x=>x.Id==group)!=1)throw ConfigurationService.Denied();
        var universe=await Load(db,relation,h.PeriodId,r.ConfigurationId,SettlementData.Inputs(r));await Persist(actor,db,h,expected,r.ConfigurationId,universe,plan.ToArray(),ReconciliationEngine.Calculate(universe.Movements,r.ConfigurationId,universe.Configuration,plan),"preliminary.manual.removed");
    }
    private async Task Persist(ClaimsPrincipal actor,ApplicationDbContext db,ReconciliationDraft head,int? expected,Guid version,Universe universe,ManualInstruction[] plan,EngineResult result,string action,Guid? reviewId=null)
    {
        if(!result.Integrity)throw new ValidationException("Falló la conservación de movimientos; no se guardó el resultado.");
        await access.RequireAsync(actor,AppPermissions.Reconcile);var timer=Stopwatch.StartNew();await using var transaction=await db.Database.BeginTransactionAsync();var tenant=db.ScopeTenantId!.Value;var relation=head.RelationId;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM cartera.\"Relations\" WHERE \"TenantId\"={tenant} AND \"Id\"={relation} FOR UPDATE");
        await SettlementData.Writable(db,relation,head.Id);var position=await SettlementData.Position(db,relation);if(position.Generation!=universe.PositionGeneration||position.Id!=universe.PreviousSnapshotId)throw new ValidationException("Cambió la posición vigente. Actualice y recalcule el preliminar.");
        if(!await db.Relations.AnyAsync(x=>x.Id==relation&&x.Active))throw new ValidationException("La relación está inactiva.");
        if(expected==null)
        {if(await db.ReconciliationDrafts.AnyAsync(x=>x.RelationId==relation&&x.PeriodId==head.PeriodId))throw new ValidationException("El período ya tiene un preliminar. Abra la revisión existente.");db.Add(head);await db.SaveChangesAsync();}
        else {head=await db.ReconciliationDrafts.SingleAsync(x=>x.Id==head.Id&&x.RelationId==relation);CheckRevision(head,expected.Value);}
        var revision=new PreliminaryRevision{TenantId=tenant,RelationId=relation,DraftId=head.Id,ConfigurationId=version,Number=head.Revision+1,ActorId=ConfigurationService.Id(actor),FilesJson=Json(universe.Files),InstructionsJson=Json(plan),EngineVersion=ReconciliationEngine.Version,Fingerprint=result.Fingerprint,PreviousSnapshotId=universe.PreviousSnapshotId,PositionGeneration=universe.PositionGeneration,InputFilesJson=Json(universe.Inputs)};db.Add(revision);await db.SaveChangesAsync();
        var connection=(NpgsqlConnection)db.Database.GetDbConnection();
        var previousIds=universe.Movements.Where(x=>x.Previous).Select(x=>x.Id).ToHashSet();
        await using(var copy=await connection.BeginBinaryImportAsync("COPY cartera.\"PreliminaryItems\" (\"Id\",\"TenantId\",\"RelationId\",\"RevisionId\",\"MovementId\",\"State\",\"GroupId\",\"Rule\",\"Classification\",\"Previous\") FROM STDIN (FORMAT BINARY)"))
        {
            foreach(var item in result.Assignments)
            {await copy.StartRowAsync();await copy.WriteAsync(Guid.NewGuid(),NpgsqlDbType.Uuid);await copy.WriteAsync(tenant,NpgsqlDbType.Uuid);await copy.WriteAsync(relation,NpgsqlDbType.Uuid);await copy.WriteAsync(revision.Id,NpgsqlDbType.Uuid);await copy.WriteAsync(item.MovementId,NpgsqlDbType.Uuid);await copy.WriteAsync(item.State,NpgsqlDbType.Text);if(item.GroupId is {} group)await copy.WriteAsync(group,NpgsqlDbType.Uuid);else await copy.WriteNullAsync();await copy.WriteAsync(item.Rule,NpgsqlDbType.Text);await copy.WriteAsync(item.Classification,NpgsqlDbType.Text);await copy.WriteAsync(previousIds.Contains(item.MovementId),NpgsqlDbType.Boolean);}
            await copy.CompleteAsync();
        }
        var sides=universe.Movements.ToDictionary(x=>x.Id,x=>x.Side);
        int Groups(string state,string? side=null)=>result.Assignments.Where(x=>x.State==state&&(side==null||sides[x.MovementId]==side)).Select(x=>x.GroupId).Distinct().Count();
        revision.SummaryJson=Json(new PreliminarySummary(universe.Movements.Count(x=>!x.Previous),universe.Movements.Count(x=>x.Previous),Groups("Automatic"),Groups("Canceled","Entity"),Groups("Canceled","Processor"),Groups("ManualPRE"),Groups("ManualPOST"),result.Assignments.Count(x=>x.State=="Pending"),result.Integrity,result.Totals));
        revision.ConflictsJson=Json(result.Conflicts);revision.TimingsJson=Json(new{ReadMs=universe.ReadMs,Engine=result.Timings,PersistenceBeforeCommitMs=timer.Elapsed.TotalMilliseconds,TotalBeforeCommitMs=universe.ReadMs+result.Timings.TotalMs+timer.Elapsed.TotalMilliseconds});revision.State=result.Valid?"Valid":"Conflict";
        await db.SaveChangesAsync();
        head.Revision=revision.Number;head.CurrentRevisionId=revision.Id;
        await SettlementData.Saved(db,actor,revision);
        if(reviewId is {} id)
        {var review=await db.ManualFileReviews.SingleOrDefaultAsync(x=>x.Id==id&&x.RelationId==relation&&x.DraftId==head.Id&&x.Status=="Review")??throw new ValidationException("La revisión manual ya fue aplicada.");review.Status="Applied";review.AppliedRevisionId=revision.Id;}
        ConfigurationService.Audit(db,actor,action,$"{head.Id}/revisión {revision.Number}/{revision.State}/{revision.Fingerprint}");await db.SaveChangesAsync();await transaction.CommitAsync();
    }
    private static void CheckRevision(ReconciliationDraft head,int expected)
    {if(head.Revision!=expected)throw new ValidationException("Otro operador modificó el preliminar. Recargue antes de continuar.");}
    public async Task<MovementPage> MovementsAsync(ClaimsPrincipal actor,Guid relation,Guid draft,string side,MovementFilter filter,int page=0,string stage="",Guid? editGroup=null,Guid? groupId=null,Guid? historicalRevisionId=null)
    {
        filter=Read<MovementFilter>(Json(filter));
        await using var db=await access.OpenTenantAsync(actor,AppPermissions.Results);var(h,r)=await Current(db,relation,draft);if(historicalRevisionId is {} historical)r=await db.PreliminaryRevisions.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==historical&&x.RelationId==relation&&x.DraftId==draft&&x.State!="Building")??throw ConfigurationService.Denied();
        var query=from item in db.PreliminaryItems.AsNoTracking() join m in db.Movements.AsNoTracking() on item.MovementId equals m.Id where item.RevisionId==r.Id&&item.RelationId==relation&&(side==""||m.Side==side) select new {Movement=m,item.State,item.GroupId,item.Classification,item.Rule,Previous=item.Previous||m.InitialPending};
        if(stage=="PRE")query=query.Where(x=>x.State!="ManualPRE"&&x.State!="ManualPOST"||x.GroupId==editGroup&&editGroup!=null);
        if(stage=="POST")query=query.Where(x=>x.State=="Pending"||x.GroupId==editGroup&&editGroup!=null);
        if(groupId!=null)query=query.Where(x=>x.GroupId==groupId);
        query=query.Where(x=>(filter.Reference==""||x.Movement.Reference.Contains(filter.Reference))&&(filter.Description==""||x.Movement.Description.Contains(filter.Description))&&(filter.Nature==""||x.Movement.Nature==filter.Nature)&&(filter.State==""||x.State==filter.State)&&(filter.Classification==""||x.Classification.Contains(filter.Classification))&&(!filter.From.HasValue||x.Movement.StartDate>=filter.From)&&(!filter.To.HasValue||x.Movement.StartDate<=filter.To)&&(!filter.Amount.HasValue||x.Movement.Amount==filter.Amount)&&(!filter.Previous.HasValue||x.Previous==filter.Previous));
        var count=await query.CountAsync();var ordered=filter.Sort switch{"Amount"=>query.OrderBy(x=>x.Movement.Amount).ThenBy(x=>x.Movement.Id),"Reference"=>query.OrderBy(x=>x.Movement.Reference).ThenBy(x=>x.Movement.Id),_=>query.OrderBy(x=>x.Movement.StartDate).ThenBy(x=>x.Movement.Id)};
        return new(await ordered.Skip(Math.Clamp(page,0,100000)*50).Take(50).Select(x=>new MovementRow(x.Movement,x.State,x.GroupId,x.Classification,x.Rule,x.Previous)).ToArrayAsync(),count);
    }
    public async Task<NormalizedMovement[]> SelectionAsync(ClaimsPrincipal actor,Guid relation,Guid draft,Guid[] ids)
    {await using var db=await access.OpenTenantAsync(actor,AppPermissions.Reconcile);var(h,r)=await Current(db,relation,draft);var rows=await(from i in db.PreliminaryItems join m in db.Movements.AsNoTracking() on i.MovementId equals m.Id where i.RevisionId==r.Id&&i.RelationId==relation&&ids.Contains(m.Id) select m).ToArrayAsync();if(rows.Length!=ids.Distinct().Count())throw ConfigurationService.Denied();return rows;}
    public async Task<ManualFileReview> ReviewManualAsync(ClaimsPrincipal actor,Guid relation,Guid draft,int expected,string stage,string name,byte[] bytes)
    {
        if(stage is not("PRE" or "POST")||bytes.Length is 0 or >2097152||name.Length>200||name.Any(char.IsControl)||name.Contains('/')||name.Contains('\\')||!new[]{".csv",".txt",".tsv"}.Contains(Path.GetExtension(name).ToLowerInvariant()))throw new ValidationException("Use un CSV/TXT/TSV manual de hasta 2 MiB, con etapa PRE o POST.");
        await using var db=await access.OpenTenantAsync(actor,AppPermissions.Reconcile);var(h,r)=await Current(db,relation,draft);CheckRevision(h,expected);var universe=await Load(db,relation,h.PeriodId,r.ConfigurationId,SettlementData.Inputs(r));var plan=Read<ManualInstruction[]>(r.InstructionsJson);var result=ReconciliationEngine.Calculate(universe.Movements,r.ConfigurationId,universe.Configuration,plan);
        var allowed=result.Assignments.Where(x=>stage=="POST"?x.State=="Pending":x.State is not("ManualPRE" or "ManualPOST")).Select(x=>x.MovementId).ToHashSet();var profile=universe.Configuration.Imports.Single(x=>x.Kind==(stage=="PRE"?ImportKind.ManualPre:ImportKind.ManualPost));string text;
        try{text=CsvFormat.GetEncoding(profile.Encoding).GetString(bytes);}catch(System.Text.DecoderFallbackException){throw new ValidationException("Codificación del archivo manual inválida.");}
        var rows=ManualFileParser.Parse(text,profile,universe.Configuration.Precision,universe.Movements.Where(x=>allowed.Contains(x.Id)).ToArray());
        var review=new ManualFileReview{TenantId=db.ScopeTenantId!.Value,RelationId=relation,DraftId=draft,SourceRevision=expected,Stage=stage,ActorId=ConfigurationService.Id(actor),OriginalName=name,Sha256=Convert.ToHexString(SHA256.HashData(bytes)),RowsJson=Json(rows)};
        var path=Path.Combine(await storage.GetDirectoryAsync(actor),"relations",relation.ToString("N"),"manuals");Directory.CreateDirectory(path);await File.WriteAllBytesAsync(Path.Combine(path,review.Id.ToString("N")),bytes);db.Add(review);ConfigurationService.Audit(db,actor,"preliminary.manual.reviewed",review.Id.ToString());await db.SaveChangesAsync();return review;
    }
    public async Task<ManualFileReview[]> ReviewsAsync(ClaimsPrincipal actor,Guid relation,Guid draft)
    {await using var db=await access.OpenTenantAsync(actor,AppPermissions.Reconcile);await Current(db,relation,draft);return await db.ManualFileReviews.AsNoTracking().Where(x=>x.RelationId==relation&&x.DraftId==draft&&x.Status=="Review").OrderByDescending(x=>x.CreatedAtUtc).Take(20).ToArrayAsync();}
    public async Task<(string Path,string Name)> ManualOriginalAsync(ClaimsPrincipal actor,Guid relation,Guid draft,Guid reviewId)
    {await using var db=await access.OpenTenantAsync(actor,AppPermissions.Results);await Current(db,relation,draft);var review=await db.ManualFileReviews.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==reviewId&&x.RelationId==relation&&x.DraftId==draft)??throw ConfigurationService.Denied();return(Path.Combine(await storage.GetDirectoryAsync(actor),"relations",relation.ToString("N"),"manuals",review.Id.ToString("N")),review.OriginalName);}
    public async Task ApplyManualAsync(ClaimsPrincipal actor,Guid relation,Guid draft,int expected,Guid reviewId,Dictionary<int,Guid> choices)
    {
        await using var db=await access.OpenTenantAsync(actor,AppPermissions.Reconcile);var(h,r)=await Current(db,relation,draft);CheckRevision(h,expected);var review=await db.ManualFileReviews.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==reviewId&&x.RelationId==relation&&x.DraftId==draft&&x.Status=="Review")??throw ConfigurationService.Denied();if(review.SourceRevision!=expected)throw new ValidationException("Cambió el preliminar. Vuelva a revisar el archivo antes de aplicarlo.");
        var rows=Read<ManualImportRow[]>(review.RowsJson);var members=new List<ManualSelection>();foreach(var row in rows){Guid id;if(choices.TryGetValue(row.SourceRow,out var choice))id=choice;else if(row.Candidates.Length==1&&row.Incidence=="")id=row.Candidates[0];else throw new ValidationException($"Resuelva explícitamente la fila {row.SourceRow}.");if(!row.Candidates.Contains(id)||row.Incidence.StartsWith("Más de",StringComparison.Ordinal))throw new ValidationException("La selección no corresponde a los candidatos de la fila.");members.Add(new(id,row.Classification));}
        var observations=string.Join(" | ",rows.Select(x=>x.Observations).Where(x=>x!="").Distinct());if(observations.Length>2000)observations="Observaciones por fila conservadas íntegramente en el archivo original "+review.OriginalName+".";
        var universe=await Load(db,relation,h.PeriodId,r.ConfigurationId,SettlementData.Inputs(r));var plan=Read<List<ManualInstruction>>(r.InstructionsJson);var group=ValidatedGroup(actor,new(){Stage=review.Stage,Members=members,Observations=observations,SourceReviewId=review.Id},r.ConfigurationId,universe.Movements,plan);plan.Add(group);var result=ReconciliationEngine.Calculate(universe.Movements,r.ConfigurationId,universe.Configuration,plan);if(result.Conflicts.FirstOrDefault(x=>x.GroupId==group.Id) is {} conflict)throw new ValidationException(conflict.Message);
        await Persist(actor,db,h,expected,r.ConfigurationId,universe,plan.ToArray(),result,"preliminary.manual.file.applied",review.Id);
    }
}
