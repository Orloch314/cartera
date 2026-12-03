using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace iMatch.Cartera.Core;

public static class ExactMoney
{
    public static BigInteger Units(decimal value)
    {
        var bits=decimal.GetBits(value);var n=(BigInteger)(uint)bits[0]|((BigInteger)(uint)bits[1]<<32)|((BigInteger)(uint)bits[2]<<64);var scale=(bits[3]>>16)&255;
        if(scale<=8)n*=BigInteger.Pow(10,8-scale);
        else {n=BigInteger.DivRem(n,BigInteger.Pow(10,scale-8),out var remainder);if(remainder!=0)throw new ValidationException("Importe con más de ocho decimales significativos.");}
        return bits[3]<0?-n:n;
    }
    public static string Format(BigInteger value)
    {var n=BigInteger.Abs(value);var whole=BigInteger.DivRem(n,100000000,out var rest);return (value.Sign<0?"-":"")+whole.ToString(CultureInfo.InvariantCulture)+(rest.IsZero?"":"."+((int)rest).ToString("D8",CultureInfo.InvariantCulture).TrimEnd('0'));}
    public static string Sum(IEnumerable<decimal> values)=>Format(values.Aggregate(BigInteger.Zero,(sum,x)=>sum+Units(x)));
}
public sealed record EngineMovement(Guid Id,string Side,string Nature,DateOnly StartDate,string Description,string Reference,decimal Amount,string FileHash,int SourceRow,bool Previous);
public sealed record ManualSelection(Guid MovementId,string Classification="");
public sealed class ManualInstruction
{
    public Guid Id {get;set;}=Guid.NewGuid();
    public string Stage {get;set;}="PRE";
    public string Classification {get;set;}="";
    public string Observations {get;set;}="";
    public List<ManualSelection> Members {get;set;}=[];
    public string ActorId {get;set;}="";
    public DateTimeOffset CreatedAtUtc {get;set;}=DateTimeOffset.UtcNow;
    public Guid ConfigurationId {get;set;}
    public Guid? SourceReviewId {get;set;}
}
public sealed record EngineAssignment(Guid MovementId,string State,Guid? GroupId,string Rule,string Classification="");
public sealed record ManualConflict(Guid GroupId,string Stage,string Message);
public sealed record LedgerTotal(string Side,string Nature,string State,int Count,string Amount);
public sealed record EngineTimings(double PreparationMs,double PreMs,double AutomaticMs,double CancellationMs,double PostMs,double ControlsMs,double TotalMs,long AllocatedBytes);
public sealed record EngineResult(EngineAssignment[] Assignments,LedgerTotal[] Totals,ManualConflict[] Conflicts,bool Integrity,string Fingerprint,EngineTimings Timings)
{
    public bool Valid=>Integrity&&Conflicts.Length==0;
}

/// <summary>Specific, deterministic Cartera engine. No I/O, database or UI dependencies.</summary>
public static class ReconciliationEngine
{
    public const string Version="cartera-1";
    private static readonly IComparer<EngineMovement> Chronology=Comparer<EngineMovement>.Create((a,b)=>
    {var c=a.StartDate.CompareTo(b.StartDate);if(c==0)c=StringComparer.Ordinal.Compare(a.FileHash,b.FileHash);if(c==0)c=a.SourceRow.CompareTo(b.SourceRow);return c==0?a.Id.CompareTo(b.Id):c;});
    public static EngineResult Calculate(IReadOnlyCollection<EngineMovement> input,Guid configurationId,RelationConfiguration configuration,IReadOnlyCollection<ManualInstruction>? instructions=null)
    {
        var clock=Stopwatch.StartNew();var memory=GC.GetTotalAllocatedBytes(false);configuration.Validate();
        var ordered=input.Order(Chronology).ToArray();var byId=new Dictionary<Guid,EngineMovement>(ordered.Length);
        foreach(var m in ordered)
            if(m.Id==Guid.Empty||!byId.TryAdd(m.Id,m)||m.Side is not("Entity" or "Processor")||m.Nature is not("D" or "C"))throw new ValidationException("Universo inválido o identificadores duplicados.");
        var plan=(instructions??[]).OrderBy(x=>x.Id).ToArray();if(plan.Select(x=>x.Id).Distinct().Count()!=plan.Length)throw new ValidationException("Identificadores de grupo duplicados.");
        var duplicates=plan.SelectMany(g=>g.Members.Select(m=>(g.Id,m.MovementId))).GroupBy(x=>x.MovementId).Where(g=>g.Count()>1).SelectMany(g=>g.Select(x=>x.Id)).ToHashSet();
        var assigned=new Dictionary<Guid,EngineAssignment>(ordered.Length);var conflicts=new List<ManualConflict>();
        var prep=clock.Elapsed.TotalMilliseconds;
        void ApplyManual(string stage)
        {
            foreach(var group in plan.Where(x=>x.Stage==stage))
            {
                string? error=null;
                if(group.Members.Count<2||duplicates.Contains(group.Id))error="Un grupo requiere al menos dos IDs distintos y sin uso en otros grupos.";
                else if(group.Members.Any(x=>!byId.ContainsKey(x.MovementId)||assigned.ContainsKey(x.MovementId)))error="Hay movimientos inexistentes o ya utilizados por una etapa anterior.";
                else
                {
                    var balances=new Dictionary<string,BigInteger>(StringComparer.Ordinal);
                    foreach(var member in group.Members)
                    {
                        var classification=string.IsNullOrWhiteSpace(member.Classification)?group.Classification:member.Classification;
                        if(configuration.BalanceByClassification&&string.IsNullOrWhiteSpace(classification)){error="Cada movimiento debe tener clasificación.";break;}
                        var key=configuration.BalanceByClassification?classification:"";var m=byId[member.MovementId];balances.TryGetValue(key,out var total);balances[key]=total+(m.Nature=="D"?1:-1)*ExactMoney.Units(m.Amount);
                    }
                    if(error==null&&balances.Values.Any(x=>!x.IsZero))error=configuration.BalanceByClassification?"Cada clasificación debe cuadrar exactamente.":"Los débitos y créditos del grupo deben cuadrar exactamente.";
                }
                if(error!=null){conflicts.Add(new(group.Id,stage,error));continue;}
                foreach(var member in group.Members)assigned.Add(member.MovementId,new(member.MovementId,"Manual"+stage,group.Id,"Grupo manual "+stage,string.IsNullOrWhiteSpace(member.Classification)?group.Classification:member.Classification));
            }
        }
        foreach(var invalid in plan.Where(x=>x.Stage is not("PRE" or "POST")))conflicts.Add(new(invalid.Id,invalid.Stage,"Etapa manual inválida."));
        ApplyManual("PRE");var pre=clock.Elapsed.TotalMilliseconds-prep;
        var rules=configuration.Correspondences.Select((x,i)=>(Rule:x,Index:i)).Where(x=>x.Rule.Active).ToDictionary(x=>(x.Rule.Processor,x.Rule.Entity),x=>x.Index);
        var allowed=rules.Keys.GroupBy(x=>x.Entity,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.Select(x=>x.Processor).ToArray(),StringComparer.Ordinal);
        var candidates=ordered.Where(x=>x.Side=="Processor"&&!assigned.ContainsKey(x.Id)).GroupBy(x=>(x.Reference,x.Amount,x.Nature,x.Description)).ToDictionary(g=>g.Key,g=>new Queue<EngineMovement>(g));
        EngineMovement? Available(Queue<EngineMovement> queue){while(queue.TryPeek(out var m)&&assigned.ContainsKey(m.Id))queue.Dequeue();return queue.TryPeek(out var found)?found:null;}
        void Pair(EngineMovement a,EngineMovement b,string state,string rule)
        {var id=StableId(configurationId+"|"+state+"|"+rule+"|"+a.Id+"|"+b.Id);assigned.Add(a.Id,new(a.Id,state,id,rule));assigned.Add(b.Id,new(b.Id,state,id,rule));}
        foreach(var entity in ordered.Where(x=>x.Side=="Entity"))
        {
            if(assigned.ContainsKey(entity.Id)||!allowed.TryGetValue(entity.Description,out var descriptions))continue;
            EngineMovement? best=null;
            foreach(var description in descriptions)
                if(candidates.TryGetValue((entity.Reference,entity.Amount,Opposite(entity.Nature),description),out var queue)&&Available(queue) is {} found&&(best==null||Chronology.Compare(found,best)<0))best=found;
            if(best!=null)Pair(entity,best,"Automatic","Correspondencia "+(rules[(best.Description,entity.Description)]+1));
        }
        var automatic=clock.Elapsed.TotalMilliseconds-prep-pre;
        foreach(var side in new[]{"Entity","Processor"})
        {
            if(!(side=="Entity"?configuration.EntityCancellation:configuration.ProcessorCancellation))continue;
            var catalog=(side=="Entity"?configuration.EntityCancelables:configuration.ProcessorCancelables).Select((x,i)=>(x,i)).Where(x=>x.x.Active).ToDictionary(x=>x.x.Description,x=>x.i,StringComparer.Ordinal);
            var movements=ordered.Where(x=>x.Side==side&&!assigned.ContainsKey(x.Id)&&catalog.ContainsKey(x.Description)).ToArray();
            var queues=movements.GroupBy(x=>(x.Reference,x.Amount,x.Nature,x.Description)).ToDictionary(g=>g.Key,g=>new Queue<EngineMovement>(g));
            foreach(var m in movements)
                if(!assigned.ContainsKey(m.Id)&&queues.TryGetValue((m.Reference,m.Amount,Opposite(m.Nature),m.Description),out var queue)&&Available(queue) is {} other)
                    Pair(m,other,"Canceled","Catálogo "+(side=="Entity"?"entidad":"procesadora")+", entrada "+(catalog[m.Description]+1));
        }
        var cancellation=clock.Elapsed.TotalMilliseconds-prep-pre-automatic;ApplyManual("POST");var post=clock.Elapsed.TotalMilliseconds-prep-pre-automatic-cancellation;
        foreach(var m in ordered)if(!assigned.ContainsKey(m.Id))assigned.Add(m.Id,new(m.Id,"Pending",null,""));
        var result=ordered.Select(x=>assigned[x.Id]).ToArray();var totals=new List<LedgerTotal>();
        foreach(var group in ordered.GroupBy(x=>(x.Side,x.Nature,x.Previous)))totals.Add(new(group.Key.Side,group.Key.Nature,group.Key.Previous?"InputPrevious":"InputCurrent",group.Count(),ExactMoney.Sum(group.Select(x=>x.Amount))));
        foreach(var group in ordered.GroupBy(x=>(x.Side,x.Nature,State:assigned[x.Id].State)))totals.Add(new(group.Key.Side,group.Key.Nature,group.Key.State,group.Count(),ExactMoney.Sum(group.Select(x=>x.Amount))));
        var integrity=CheckIntegrity(ordered,result);
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Hash(string value)=>hash.AppendData(Encoding.UTF8.GetBytes(value+"\n"));
        Hash(Version);Hash(configurationId.ToString());Hash(configuration.ToJson());
        foreach(var instruction in plan)Hash(JsonSerializer.Serialize(instruction));
        foreach(var m in ordered){Hash(JsonSerializer.Serialize(new{m.Id,m.Side,m.Nature,Date=m.StartDate.ToString("O",CultureInfo.InvariantCulture),m.Description,m.Reference,Amount=m.Amount.ToString("G29",CultureInfo.InvariantCulture),m.FileHash,m.SourceRow,m.Previous}));Hash(JsonSerializer.Serialize(assigned[m.Id]));}
        foreach(var c in conflicts)Hash(c.GroupId+"|"+c.Message);
        var controls=clock.Elapsed.TotalMilliseconds-prep-pre-automatic-cancellation-post;
        return new(result,totals.ToArray(),conflicts.ToArray(),integrity,Convert.ToHexString(hash.GetHashAndReset()),new(prep,pre,automatic,cancellation,post,controls,clock.Elapsed.TotalMilliseconds,GC.GetTotalAllocatedBytes(false)-memory));
    }
    public static bool CheckIntegrity(IReadOnlyCollection<EngineMovement> input,IReadOnlyCollection<EngineAssignment> output)
    {
        if(input.Count!=output.Count||output.Select(x=>x.MovementId).Distinct().Count()!=output.Count)return false;
        var ids=input.Select(x=>x.Id).ToHashSet();if(!ids.SetEquals(output.Select(x=>x.MovementId)))return false;
        var byId=input.ToDictionary(x=>x.Id);
        foreach(var g in input.GroupBy(x=>(x.Side,x.Nature)))
        {
            var result=output.Where(x=>byId[x.MovementId].Side==g.Key.Side&&byId[x.MovementId].Nature==g.Key.Nature).ToArray();
            if(result.Length!=g.Count()||ExactMoney.Sum(g.Select(x=>x.Amount))!=ExactMoney.Sum(result.Select(x=>byId[x.MovementId].Amount)))return false;
        }
        return output.All(x=>x.State is "Automatic" or "Canceled" or "ManualPRE" or "ManualPOST" or "Pending");
    }
    private static string Opposite(string nature)=>nature=="D"?"C":"D";
    private static Guid StableId(string value)=>new(SHA256.HashData(Encoding.UTF8.GetBytes(value)).AsSpan(0,16));
}
