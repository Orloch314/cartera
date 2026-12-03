using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using iMatch.Cartera.Core;
using Microsoft.EntityFrameworkCore;
namespace iMatch.Cartera.Infrastructure;

public sealed record ExportMovement(NormalizedMovement Movement,string State,Guid? GroupId,string Classification,bool Previous,string FileHash);
public sealed class SnapshotExportService(AccessService access,TenantStorage storage)
{
    private static T Read<T>(string value)=>SettlementData.Read<T>(value);
    private static string Hash(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    public async Task<ExportBatch[]> BatchesAsync(ClaimsPrincipal actor,Guid relation,Guid snapshot)
    {await using var db=await access.OpenTenantAsync(actor,AppPermissions.Results);if(!await db.ClosingSnapshots.AnyAsync(x=>x.Id==snapshot&&x.RelationId==relation))throw ConfigurationService.Denied();return await db.ExportBatches.AsNoTracking().Where(x=>x.SnapshotId==snapshot&&x.RelationId==relation).OrderByDescending(x=>x.CreatedAtUtc).Take(30).ToArrayAsync();}
    public async Task<ExportArtifact[]> ArtifactsAsync(ClaimsPrincipal actor,Guid relation,Guid snapshot)
    {await using var db=await access.OpenTenantAsync(actor,AppPermissions.Results);return await db.ExportArtifacts.AsNoTracking().Where(x=>x.RelationId==relation&&x.SnapshotId==snapshot).OrderBy(x=>x.GeneratedAtUtc).ThenBy(x=>x.Name).ToArrayAsync();}
    public async Task<Guid> GenerateAsync(ClaimsPrincipal actor,Guid relation,Guid snapshotId,Guid? alternativeConfiguration=null,bool regenerate=false)
    {
        await using var db=await access.OpenTenantAsync(actor,AppPermissions.Export);if(alternativeConfiguration!=null)await access.RequireAsync(actor,AppPermissions.Settings);
        var snapshot=await db.ClosingSnapshots.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==snapshotId&&x.RelationId==relation)??throw ConfigurationService.Denied();var revision=await db.PreliminaryRevisions.AsNoTracking().SingleAsync(x=>x.Id==snapshot.RevisionId);
        var profiles=Read<List<ExportProfile>>(snapshot.ProfilesJson);var names=Read<ExportNames>(snapshot.NamesJson);var configId=snapshot.ConfigurationId;
        if(alternativeConfiguration is {} configuration){var c=await db.ConfigurationVersions.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==configuration&&x.RelationId==relation&&x.State=="Published")??throw ConfigurationService.Denied();var parsed=RelationConfiguration.FromJson(c.ConfigurationJson);profiles=ExportContracts.Profiles(parsed,false);names=parsed.ExportNames;configId=configuration;}
        var key=alternativeConfiguration?.ToString()??"original";ExportBatch batch;
        await using(var tx=await db.Database.BeginTransactionAsync())
        {
            var tenant=db.ScopeTenantId!.Value;await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM cartera.\"ClosingSnapshots\" WHERE \"TenantId\"={tenant} AND \"Id\"={snapshotId} FOR UPDATE");
            var active=await db.ExportBatches.SingleOrDefaultAsync(x=>x.SnapshotId==snapshotId&&x.ProfileKey==key&&x.State=="Generating");if(active!=null&&active.CreatedAtUtc>DateTimeOffset.UtcNow.AddMinutes(-10))throw new ValidationException("La exportación ya está en generación; espere o reintente después.");if(active!=null){active.State="Failed";active.Error="Intento interrumpido; venció el tiempo de generación.";active.FinishedAtUtc=DateTimeOffset.UtcNow;await db.SaveChangesAsync();}
            var ready=await db.ExportBatches.AsNoTracking().Where(x=>x.SnapshotId==snapshotId&&x.ProfileKey==key&&x.State=="Ready").OrderByDescending(x=>x.CreatedAtUtc).FirstOrDefaultAsync();if(ready!=null&&!regenerate){await tx.CommitAsync();return ready.Id;}
            batch=await db.ExportBatches.Where(x=>x.SnapshotId==snapshotId&&x.ProfileKey==key&&x.State=="Pending").FirstOrDefaultAsync()??new(){TenantId=tenant,RelationId=relation,SnapshotId=snapshotId,AlternativeConfigurationId=alternativeConfiguration,ProfileKey=key};if(db.Entry(batch).State==EntityState.Detached)db.Add(batch);batch.State="Generating";batch.ActorId=ConfigurationService.Id(actor);batch.CreatedAtUtc=DateTimeOffset.UtcNow;ConfigurationService.Audit(db,actor,"export.started",$"{snapshotId}/{batch.Id}/{key}");await db.SaveChangesAsync();await tx.CommitAsync();
        }
        try
        {
            var rows=await(from item in db.PreliminaryItems.AsNoTracking() join m in db.Movements.AsNoTracking() on item.MovementId equals m.Id join f in db.ImportedFiles on m.FileId equals f.Id where item.RevisionId==snapshot.RevisionId&&item.RelationId==relation select new ExportMovement(m,item.State,item.GroupId,item.Classification,item.Previous||m.InitialPending,f.Sha256)).ToArrayAsync();
            var numbers=new Dictionary<Guid,int>();foreach(var side in new[]{"Entity","Processor"}){var number=0;foreach(var row in rows.Where(x=>x.Movement.Side==side).OrderBy(x=>x.Previous).ThenBy(x=>x.FileHash,StringComparer.Ordinal).ThenBy(x=>x.Movement.SourceRow).ThenBy(x=>x.Movement.Id))numbers.Add(row.Movement.Id,++number);}
            var ordered=rows.OrderBy(x=>x.Movement.Side=="Entity"?0:1).ThenBy(x=>numbers[x.Movement.Id]).ToArray();var groups=rows.Where(x=>x.GroupId.HasValue).GroupBy(x=>x.GroupId!.Value).ToDictionary(x=>x.Key,x=>x.ToArray());
            var files=Read<FileEvidence[]>(revision.FilesJson);var prefix=CommonPrefix(files.Where(x=>!x.CarrySource&&x.Kind is ImportKind.Entity or ImportKind.Processor).Select(x=>x.Name).Take(2).ToArray());
            var directory=Path.Combine(await storage.GetDirectoryAsync(actor),"relations",relation.ToString("N"),"exports",snapshotId.ToString("N"));Directory.CreateDirectory(directory);var artifacts=new List<ExportArtifact>();var usedNames=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var profile in profiles)
            {
                var dataSet=ExportContracts.DataSet(profile);var sides=dataSet is "Pending" or "Cancellation"?new[]{"Entity","Processor"}:new[]{""};
                foreach(var side in sides)
                {
                    var suffix=side==""?"":"_"+(side=="Entity"?names.EntityLabel:names.ProcessorLabel);var baseName=dataSet is "ControlLog" or "ManualIncidents"?prefix+"_"+profile.FileName:profile.FileName;
                    var name=(alternativeConfiguration!=null?"alternativa_":"")+profile.Prefix+baseName+suffix+profile.Suffix;ValidateName(name);if(!usedNames.Add(name))throw new ValidationException("Los perfiles generan nombres de archivo repetidos.");
                    var artifact=new ExportArtifact{TenantId=snapshot.TenantId,RelationId=relation,SnapshotId=snapshotId,BatchId=batch.Id,DataSet=dataSet,ProfileName=profile.Name,ConfigurationId=configId,Name=name,ActorId=batch.ActorId};
                    var target=Path.Combine(directory,artifact.Id.ToString("N"));var temporary=target+".tmp";
                    await using(var stream=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true))
                    await using(var writer=new StreamWriter(stream,OutputEncoding(profile),65536))
                    {
                        if(dataSet=="ControlLog")await WriteControls(writer,snapshot,revision,profile,names,ordered,prefix);
                        else if(dataSet=="ManualIncidents")await WriteIncidents(writer,db,snapshot,revision,ordered,profile);
                        else
                        {
                            var data=Data(dataSet,side,ordered,groups,numbers,names,snapshot,revision,prefix);IOrderedEnumerable<Dictionary<string,object?>>? sorted=null;foreach(var field in profile.SortKeys)sorted=sorted==null?data.OrderBy(r=>r.GetValueOrDefault(field),ValueComparer):sorted.ThenBy(r=>r.GetValueOrDefault(field),ValueComparer);
                            if(profile.HasHeader)await writer.WriteAsync(CsvFormat.Write(new[]{profile.Columns.Select(x=>x.Header)},profile.Delimiter));
                            foreach(var record in sorted??data)await writer.WriteAsync(CsvFormat.Write(new[]{profile.Columns.Select(c=>c.Constant??FormatField(c.Field,record.GetValueOrDefault(c.Field),profile))},profile.Delimiter));
                        }
                    }
                    await using(var input=File.OpenRead(temporary)){artifact.Bytes=input.Length;artifact.Sha256=Convert.ToHexString(await SHA256.HashDataAsync(input));}File.Move(temporary,target);artifacts.Add(artifact);
                }
            }
            var manifest=new ExportArtifact{TenantId=snapshot.TenantId,RelationId=relation,SnapshotId=snapshotId,BatchId=batch.Id,DataSet="Manifest",ProfileName="Manifiesto de trazabilidad",ConfigurationId=configId,Name=(alternativeConfiguration!=null?"alternativa_":"")+"manifiesto.json",ActorId=batch.ActorId};
            var manifestPath=Path.Combine(directory,manifest.Id.ToString("N"));await using(var output=File.Create(manifestPath+".tmp"))await JsonSerializer.SerializeAsync(output,new{snapshot.Id,snapshot.Fingerprint,snapshot.RevisionId,ConfigurationId=configId,Alternative=alternativeConfiguration!=null,Controls=JsonSerializer.Deserialize<JsonElement>(revision.SummaryJson),ManualGroups=JsonSerializer.Deserialize<JsonElement>(revision.InstructionsJson),Files=artifacts.Select(x=>new{x.Name,x.Bytes,x.Sha256}),Movements=ordered.Select(x=>new{DurableId=x.Movement.Id,LocalId=numbers[x.Movement.Id],x.Movement.Side,x.Movement.FileId,x.Movement.SourceRow,x.Previous})});await using(var content=File.OpenRead(manifestPath+".tmp")){manifest.Bytes=content.Length;manifest.Sha256=Convert.ToHexString(await SHA256.HashDataAsync(content));}File.Move(manifestPath+".tmp",manifestPath);artifacts.Add(manifest);
            await using var completed=await db.Database.BeginTransactionAsync();db.ExportArtifacts.AddRange(artifacts);batch.State="Ready";batch.FinishedAtUtc=DateTimeOffset.UtcNow;ConfigurationService.Audit(db,actor,"export.completed",$"{snapshotId}/{batch.Id}/{artifacts.Count}");await db.SaveChangesAsync();await completed.CommitAsync();return batch.Id;
        }
        catch(Exception)
        {db.ChangeTracker.Clear();var failed=await db.ExportBatches.SingleAsync(x=>x.Id==batch.Id);if(failed.State!="Ready"){failed.State="Failed";failed.Error="No se completó la generación. El cierre permanece confirmado; revise almacenamiento y perfiles y reintente.";failed.FinishedAtUtc=DateTimeOffset.UtcNow;ConfigurationService.Audit(db,actor,"export.failed",$"{snapshotId}/{batch.Id}");await db.SaveChangesAsync();}throw;}
    }
    private static readonly IComparer<object?> ValueComparer=Comparer<object?>.Create((a,b)=>
    {if(a==null||a is string s&&s=="")return b==null||b is string t&&t==""?0:-1;if(b==null||b is string q&&q=="")return 1;if(a.GetType()==b.GetType()&&a is IComparable comparable)return comparable.CompareTo(b);return StringComparer.Ordinal.Compare(Convert.ToString(a,CultureInfo.InvariantCulture),Convert.ToString(b,CultureInfo.InvariantCulture));});
    private static string CommonPrefix(string[] files){if(files.Length<2)return"";var a=Path.GetFileNameWithoutExtension(files[0]);var b=Path.GetFileNameWithoutExtension(files[1]);var n=0;while(n<a.Length&&n<b.Length&&a[n]==b[n])n++;return a[..n];}
    private static void ValidateName(string name){if(name.Length is <1 or >250||name is "." or ".."||name.Any(char.IsControl)||name.IndexOfAny(['/', '\\',':','*','?','"','<','>','|'])>=0)throw new ValidationException("Nombre de exportación inválido o demasiado largo.");}
    private static Encoding OutputEncoding(ExportProfile p)=>p.Encoding.ToLowerInvariant() switch{"utf-8"=>new UTF8Encoding(p.EmitBom,true),"utf-16"=>new UnicodeEncoding(false,p.EmitBom,true),_=>CsvFormat.GetEncoding(p.Encoding)};
    private static string Format(object? value,ExportProfile profile)
    {var culture=(CultureInfo)CultureInfo.InvariantCulture.Clone();culture.NumberFormat.NumberDecimalSeparator=profile.DecimalSeparator;culture.NumberFormat.NumberGroupSeparator=profile.ThousandsSeparator;return value switch{null=>"",decimal money=>money.ToString(profile.MoneyFormat,culture),DateOnly date=>date.ToString(profile.DateFormat,CultureInfo.InvariantCulture),DateTimeOffset time=>time.ToString(profile.DateTimeFormat,CultureInfo.InvariantCulture),_=>Convert.ToString(value,CultureInfo.InvariantCulture)??""};}
    private static Dictionary<string,object?> Row()=>Defaults.ExportFields.ToDictionary(x=>x,_=>(object?)"");
    private static IEnumerable<Dictionary<string,object?>> Data(string dataSet,string side,ExportMovement[] rows,Dictionary<Guid,ExportMovement[]> groups,Dictionary<Guid,int> numbers,ExportNames names,ClosingSnapshot snapshot,PreliminaryRevision revision,string prefix)
    {
        string IdPrefix(string s)=>s=="Entity"?names.EntityIdPrefix:names.ProcessorIdPrefix;
        Dictionary<string,object?> Movement(ExportMovement x)
        {var m=x.Movement;var r=Row();r["Id"]=numbers[m.Id];r["Side"]=m.Side;r["Type"]=m.Nature;r["StartDate"]=m.StartDate;r["EndDate"]=m.EndDate;r["Description"]=m.Description;r["Reference"]=m.Reference;r["Amount"]=m.Amount;r["Classification"]=x.Classification;r["Origin"]=m.Side=="Entity"?names.EntityOrigin:names.ProcessorOrigin;r["Provenance"]=x.Previous?"previo":"actual";r["State"]=x.State switch{"Automatic"=>"conciliado","Canceled"=>"cancelado","ManualPRE" or "ManualPOST"=>"cruce_manual",_=>"pendiente"};r["Credit"]=m.Nature=="C"?m.Amount:0m;r["Debit"]=m.Nature=="D"?m.Amount:0m;if(x.State is "ManualPRE" or "ManualPOST")r["Pair"]=IdPrefix(m.Side=="Entity"?"Processor":"Entity")+"-1";else if(x.GroupId is {} g){var other=groups[g].Single(y=>y.Movement.Id!=m.Id);r["Pair"]=IdPrefix(other.Movement.Side)+numbers[other.Movement.Id];}return r;}
        if(dataSet is "Pending" or "Unified")
        {foreach(var x in rows.Where(x=>dataSet=="Unified"||x.State=="Pending"&&x.Movement.Side==side)){var r=Movement(x);if(dataSet=="Unified")r["Id"]=IdPrefix(x.Movement.Side)+numbers[x.Movement.Id];yield return r;}yield break;}
        if(dataSet is "Automatic" or "Cancellation")
        {
            foreach(var group in groups.Values.Where(g=>g[0].State==(dataSet=="Automatic"?"Automatic":"Canceled")&&(side==""||g[0].Movement.Side==side)).OrderBy(g=>dataSet=="Automatic"?numbers[g.Single(x=>x.Movement.Side=="Processor").Movement.Id]:g.Min(x=>numbers[x.Movement.Id])))
            {var a=dataSet=="Automatic"?group.Single(x=>x.Movement.Side=="Processor"):group.OrderBy(x=>numbers[x.Movement.Id]).First();var b=group.Single(x=>x.Movement.Id!=a.Movement.Id);var r=Movement(a);r["OtherId"]=numbers[b.Movement.Id];r["OtherDescription"]=b.Movement.Description;r["OtherType"]=b.Movement.Nature;r["OtherDate"]=b.Movement.StartDate;r["EqualReference"]="1";r["EqualDescription"]="1";r["EqualAmount"]="1";yield return r;}yield break;
        }
        if(dataSet=="ConsolidatedPending")
        {foreach(var block in new[]{("Processor","C"),("Processor","D"),("Entity","D"),("Entity","C")})foreach(var x in rows.Where(x=>x.State=="Pending"&&x.Movement.Side==block.Item1&&x.Movement.Nature==block.Item2)){var r=Movement(x);r["Classification"]="";r[x.Movement.Side+(x.Movement.Nature=="D"?"Debit":"Credit")]=x.Movement.Amount;yield return r;}yield break;}
        if(dataSet=="History")
        {var r=Row();r["ExecutionDate"]=snapshot.ConfirmedAtUtc;r["Prefix"]=prefix;r["Files"]=string.Join(" | ",Read<FileEvidence[]>(revision.FilesJson).Select(x=>x.Name));var balances=Read<SideBalance[]>(snapshot.BalancesJson);foreach(var s in new[]{"Entity","Processor"}){var b=balances.Single(x=>x.Side==s);r[s+"Opening"]=b.OperationalOpening;r[s+"Closing"]=b.OperationalClosing;r[s+"Canceled"]=rows.Count(x=>x.Movement.Side==s&&x.State=="Canceled");r[s+"Reconciled"]=rows.Count(x=>x.Movement.Side==s&&x.State=="Automatic");r[s+"Pending"]=rows.Count(x=>x.Movement.Side==s&&x.State=="Pending");r[s+"Credit"]=ExactMoney.Sum(rows.Where(x=>x.Movement.Side==s&&x.State=="Pending"&&x.Movement.Nature=="C").Select(x=>x.Movement.Amount));r[s+"Debit"]=ExactMoney.Sum(rows.Where(x=>x.Movement.Side==s&&x.State=="Pending"&&x.Movement.Nature=="D").Select(x=>x.Movement.Amount));}yield return r;yield break;}
        throw new ValidationException("Conjunto de exportación no admitido.");
    }
    private static string FormatField(string field,object? value,ExportProfile p)
    {
        if(value is string text && text!="" && field is "EntityCredit" or "EntityDebit" or "ProcessorCredit" or "ProcessorDebit")
        {
            var units=SettlementMoney.Parse(text);
            // Individual movements and operational balances are bounded by numeric(28,8).
            // Aggregates may exceed it: keep all digits for the original exact format.
            if(System.Numerics.BigInteger.Abs(units)<System.Numerics.BigInteger.Pow(10,28))return Format(SettlementMoney.Decimal(units),p);
            if(p.MoneyFormat=="0.############################" && p.ThousandsSeparator=="")return text.Replace(".",p.DecimalSeparator);
            throw new ValidationException("El total excede el rango del formato monetario personalizado; use el formato exacto original.");
        }
        return Format(value,p);
    }
    private static async Task WriteControls(StreamWriter writer,ClosingSnapshot snapshot,PreliminaryRevision revision,ExportProfile profile,ExportNames names,ExportMovement[] rows,string prefix)
    {
        async Task Line(params string[] fields)=>await writer.WriteAsync(string.Join(profile.Delimiter,fields)+"\r\n");var summary=Read<PreliminarySummary>(revision.SummaryJson);var b=Read<SideBalance[]>(snapshot.BalancesJson);
        string Count(string side,params string[] states)=>summary.Totals.Where(x=>x.Side==side&&states.Contains(x.State)).Sum(x=>x.Count).ToString(CultureInfo.InvariantCulture);
        string Sum(string side,string nature,string[] states,bool current=false)=>ExactMoney.Sum(rows.Where(x=>x.Movement.Side==side&&x.Movement.Nature==nature&&states.Contains(x.State)&&(!current||!x.Previous)).Select(x=>x.Movement.Amount));
        var ms=JsonDocument.Parse(revision.TimingsJson).RootElement.GetProperty("TotalBeforeCommitMs").GetDouble();var duration=TimeSpan.FromMilliseconds(ms);var seconds=(int)duration.TotalSeconds;var text=seconds>=3600?$"{seconds/3600} horas {(seconds/60)%60} minutos {seconds%60} segundos":seconds>=60?$"{seconds/60} minutos {seconds%60} segundos":$"{seconds} segundos";
        await Line("LOG: "+prefix,"Duración: "+text,"");await Line();await Line();await Line("---- Cantidad de Registros ----");await Line();await Line("ENTRADA",names.ProcessorLabel,names.EntityLabel);
        await Line("Movimientos del día",Count("Processor","InputCurrent"),Count("Entity","InputCurrent"));await Line("Pendientes previos",Count("Processor","InputPrevious"),Count("Entity","InputPrevious"));await Line("            Total ",Count("Processor","InputCurrent","InputPrevious"),Count("Entity","InputCurrent","InputPrevious"));await Line();await Line("SALIDA",names.ProcessorLabel,names.EntityLabel);
        foreach(var state in new[]{"Canceled","Automatic","Pending"})await Line(state switch{"Canceled"=>"Cancelados","Automatic"=>"Conciliados",_=>"Pendientes"},Count("Processor",state),Count("Entity",state));
        // Legacy log counts the automatic CSV. Manual N:M counts are preserved separately
        // in the frozen controls/manifest; the external legacy rows retain their contract.
        await Line("    Total ",Count("Processor","Canceled","Automatic","Pending"),Count("Entity","Canceled","Automatic","Pending"));
        await Line();await Line("---- Montos ------------------");await Line();await Line("ENTRADA",names.ProcessorLabel,names.EntityLabel);await Line("Saldo Inicial",Format(b[1].OperationalOpening,profile),Format(b[0].OperationalOpening,profile));await Line("Saldo Final",Format(b[1].OperationalClosing,profile),Format(b[0].OperationalClosing,profile));await Line("Suma Crédito",b[1].Credits,b[0].Credits);await Line("Suma Débito",b[1].Debits,b[0].Debits);await Line();await Line("SALIDA");await Line();
        var blocks=new[]{("CANCELADO",new[]{"Canceled"}),("CONCILIADO",new[]{"Automatic","ManualPRE","ManualPOST"}),("PENDIENTE",new[]{"Pending"})};
        foreach(var block in blocks){await Line(block.Item1,names.ProcessorLabel,names.EntityLabel);foreach(var nature in new[]{"C","D"})await Line(nature=="C"?"Crédito":"Débito",Sum("Processor",nature,block.Item2),Sum("Entity",nature,block.Item2));await Line();}
        await Line();await Line("---- Validación de Montos del día -------");await Line();await Line("MOVIM. DEL DÍA",names.ProcessorLabel,names.EntityLabel);await Line("Saldo Inicial (+)",Format(b[1].OperationalOpening,profile),Format(b[0].OperationalOpening,profile));
        foreach(var block in new[]{("Cancelado Crédito (+)","C",blocks[0].Item2),("Conciliado Crédito (+)","C",blocks[1].Item2),("Cancelado Débito (-)","D",blocks[0].Item2),("Conciliado Débito (-)","D",blocks[1].Item2),("Pendiente Crédito (+)","C",blocks[2].Item2),("Pendiente Débito (-)","D",blocks[2].Item2)})await Line(block.Item1,Sum("Processor",block.Item2,block.Item3,true),Sum("Entity",block.Item2,block.Item3,true));
        await Line("         Saldo Final",Format(b[1].ComputedClosing,profile),Format(b[0].ComputedClosing,profile));await Line();await Line(" Dif. con la entrada",Format(b[1].InformedClosing.HasValue&&b[1].ComputedClosing.HasValue?b[1].InformedClosing-b[1].ComputedClosing:null,profile),Format(b[0].InformedClosing.HasValue&&b[0].ComputedClosing.HasValue?b[0].InformedClosing-b[0].ComputedClosing:null,profile));
    }
    // The original five-column incident file contains unmatched manual rows only.
    // Such rows cannot reach a confirmed snapshot: PRE/POST validation is atomic.
    // Resolved ambiguities and later group edits remain in the immutable plan, original
    // manual files and manifest; they must not be fabricated as nonexistent bank rows.
    private static Task WriteIncidents(StreamWriter writer,ApplicationDbContext db,ClosingSnapshot snapshot,PreliminaryRevision revision,ExportMovement[] movements,ExportProfile profile)=>Task.CompletedTask;
    public async Task<(string Path,string Name)> DownloadAsync(ClaimsPrincipal actor,Guid relation,Guid artifactId)
    {
        await using var db=await access.OpenTenantAsync(actor,AppPermissions.Results);var artifact=await db.ExportArtifacts.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==artifactId&&x.RelationId==relation)??throw ConfigurationService.Denied();if(!await db.ExportBatches.AnyAsync(x=>x.Id==artifact.BatchId&&x.State=="Ready"))throw new ValidationException("La exportación no está completa.");var path=Path.Combine(await storage.GetDirectoryAsync(actor),"relations",relation.ToString("N"),"exports",artifact.SnapshotId.ToString("N"),artifact.Id.ToString("N"));if(!File.Exists(path))throw new ValidationException("El archivo no está disponible; regenere desde el histórico.");await using(var input=File.OpenRead(path))if(input.Length!=artifact.Bytes||Convert.ToHexString(await SHA256.HashDataAsync(input))!=artifact.Sha256)throw new ValidationException("La integridad del archivo no coincide; regenere desde el histórico.");ConfigurationService.Audit(db,actor,"export.downloaded",$"{artifact.SnapshotId}/{artifact.Id}");await db.SaveChangesAsync();return(path,artifact.Name);
    }
}
