using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Text.Json;
using iMatch.Cartera.Core;
namespace iMatch.Cartera.Tests;

public sealed class EngineTests
{
    internal static Guid Id(int n)=>Guid.Parse($"00000000-0000-0000-0000-{n:D12}");
    internal static EngineMovement M(int id,string side="Entity",string nature="D",decimal amount=10,string description="Asiento",string reference="0001",int day=1,string hash="A",int row=1,bool previous=false)=>new(Id(id),side,nature,new DateOnly(2026,1,day),description,reference,amount,hash,row,previous);
    internal static RelationConfiguration Config()=>new(){Correspondences=[new(){Processor="Descripción",Entity="Asiento"}],EntityCancelables=[new(){Description="Asiento"}],ProcessorCancelables=[new(){Description="Descripción"}]};
    private static ManualInstruction Group(string stage,params ManualSelection[] members)=>new(){Id=Id(1000),Stage=stage,Members=members.ToList(),Classification="General"};
    private static EngineResult Run(EngineMovement[] input,RelationConfiguration? config=null,params ManualInstruction[] plan)=>ReconciliationEngine.Calculate(input,Id(999),config??Config(),plan);
    private static void State(EngineResult r,Guid id,string expected)=>Assert.Equal(expected,r.Assignments.Single(x=>x.MovementId==id).State);

    [Theory]
    [InlineData("Descripción","0001",10,"C",true)]
    [InlineData("No autorizada","0001",10,"C",false)]
    [InlineData("Descripción","0002",10,"C",false)]
    [InlineData("Descripción","0001",11,"C",false)]
    [InlineData("Descripción","0001",10,"D",false)]
    [InlineData("descripción","0001",10,"C",false)]
    public void AutomaticRequiresEveryExactCondition(string description,string reference,int amount,string nature,bool matched)
    {var r=Run([M(1),M(2,"Processor",nature,amount,description,reference)]);Assert.True(r.Valid);Assert.Equal(matched?2:0,r.Assignments.Count(x=>x.State=="Automatic"));Assert.Equal(2,r.Assignments.Length);}
    [Theory][InlineData(0)][InlineData(-10)][InlineData(10)]
    public void DatesWindowSignsZeroAndDecimalRepresentationDoNotChangeExactMatching(int amount)
    {var a=M(1,amount:amount);var b=M(2,"Processor","C",amount,"Descripción") with{StartDate=new DateOnly(2000,1,1)};var r=Run([a,b]);Assert.All(r.Assignments,x=>Assert.Equal("Automatic",x.State));Assert.True(r.Integrity);}
    [Fact]public void EquivalentDecimalAndDuplicateRowsAreSeparateOperations()
    {var r=Run([M(1,amount:12.50m),M(2,amount:12.5m),M(3,"Processor","C",12.5000m,"Descripción"),M(4,"Processor","C",12.5m,"Descripción")]);Assert.Equal(4,r.Assignments.Length);Assert.Equal(2,r.Assignments.Select(x=>x.GroupId).Distinct().Count());Assert.All(r.Assignments,x=>Assert.Equal("Automatic",x.State));}
    [Fact]public void PriorityUsesDateThenOrdinalHashThenRowThenDurableIdAndIgnoresInputOrder()
    {
        var entity=M(1);var oldest=M(2,"Processor","C",description:"Descripción",day:1,hash:"B",row:1);
        var hash=M(3,"Processor","C",description:"Descripción",day:1,hash:"A",row:2);
        var row=M(4,"Processor","C",description:"Descripción",day:1,hash:"A",row:1);
        var tie=M(5,"Processor","C",description:"Descripción",day:1,hash:"A",row:1);
        var later=M(6,"Processor","C",description:"Descripción",day:2,hash:"0",row:0);
        var source=new[]{later,oldest,tie,hash,entity,row};var r=Run(source);Assert.Equal(r.Assignments.Single(x=>x.MovementId==entity.Id).GroupId,r.Assignments.Single(x=>x.MovementId==row.Id).GroupId);Assert.Equal(r.Fingerprint,Run(source.Reverse().ToArray()).Fingerprint);
        var earlier=oldest with{StartDate=new DateOnly(1999,1,1)};var byDate=Run([entity,row,earlier]);Assert.Equal(byDate.Assignments.Single(x=>x.MovementId==entity.Id).GroupId,byDate.Assignments.Single(x=>x.MovementId==earlier.Id).GroupId);
    }
    [Fact]public void ManyToManyRulesSelectOldestAuthorizedCandidateAndRecordRule()
    {var c=Config();c.Correspondences.Add(new(){Processor="Otra",Entity="Asiento"});var r=Run([M(1),M(2,"Processor","C",description:"Descripción",day:2),M(3,"Processor","C",description:"Otra",day:1)],c);State(r,Id(3),"Automatic");State(r,Id(2),"Pending");Assert.Equal("Correspondencia 2",r.Assignments.Single(x=>x.MovementId==Id(1)).Rule);}
    [Theory][InlineData(true,false,2)][InlineData(false,false,0)][InlineData(true,true,4)]
    public void CancellationsRespectIndependentSwitchesAndCatalogs(bool entity,bool processor,int expected)
    {var c=Config();c.EntityCancellation=entity;c.ProcessorCancellation=processor;var r=Run([M(1),M(2,nature:"C",day:2),M(3,"Processor","D",description:"Descripción",reference:"0002"),M(4,"Processor","C",description:"Descripción",reference:"0002")],c);Assert.Equal(expected,r.Assignments.Count(x=>x.State=="Canceled"));}
    [Theory][InlineData("Other","0001",10)][InlineData("Asiento","0002",10)][InlineData("Asiento","0001",11)]
    public void CancellationCannotRelaxDescriptionReferenceOrAmount(string desc,string reference,int amount)
    {var r=Run([M(1),M(2,nature:"C",amount:amount,description:desc,reference:reference)]);Assert.All(r.Assignments,x=>Assert.Equal("Pending",x.State));}
    [Fact]public void AutomaticPrecedesCancellationAndNeverConsumesAnIdTwice()
    {var r=Run([M(1),M(2,nature:"C"),M(3,"Processor","C",description:"Descripción")]);State(r,Id(1),"Automatic");State(r,Id(3),"Automatic");State(r,Id(2),"Pending");Assert.True(ReconciliationEngine.CheckIntegrity([M(1),M(2,nature:"C"),M(3,"Processor","C",description:"Descripción")],r.Assignments));}
    [Theory][InlineData(1,1)][InlineData(1,3)][InlineData(3,1)][InlineData(3,3)]
    public void ManualAllCardinalitiesAreExactAndNotSubjectToCorrespondences(int debits,int credits)
    {var rows=Enumerable.Range(1,debits).Select(i=>M(i,amount:credits,description:"Libre")).Concat(Enumerable.Range(100,credits).Select(i=>M(i,"Processor","C",debits,"Otra"))).ToArray();var group=Group("PRE",rows.Select(x=>new ManualSelection(x.Id)).ToArray());var r=Run(rows,null,group);Assert.True(r.Valid);Assert.All(r.Assignments,x=>Assert.Equal("ManualPRE",x.State));}
    [Theory][InlineData("PRE",0)][InlineData("POST",0)][InlineData("PRE",-5)][InlineData("POST",-5)]
    public void ManualZeroAndNegativeRemainSelectable(string stage,int amount)
    {var rows=new[]{M(1,amount:amount,description:"Libre"),M(2,"Processor","C",amount,"Otra")};var r=Run(rows,null,Group(stage,new(Id(1)),new(Id(2))));Assert.True(r.Valid);Assert.All(r.Assignments,x=>Assert.Equal("Manual"+stage,x.State));}
    [Fact]public void PreExcludesAutomaticAndPostOnlyUsesRemainingMovements()
    {var rows=new[]{M(1),M(2,"Processor","C",description:"Descripción"),M(3,"Processor","C",description:"Otra")};var pre=Group("PRE",new(Id(1)),new(Id(3)));var r=Run(rows,null,pre);State(r,Id(1),"ManualPRE");State(r,Id(2),"Pending");var post=Group("POST",new(Id(1)),new(Id(2)));var invalid=Run(rows,null,post);Assert.False(invalid.Valid);Assert.Single(invalid.Conflicts);State(invalid,Id(1),"Automatic");}
    [Fact]public void ClassificationsMustBalanceIndividuallyOnlyWhenConfigured()
    {var rows=new[]{M(1,amount:1),M(2,amount:2),M(3,"Processor","C",2,"Otra"),M(4,"Processor","C",1,"Otra")};var group=Group("PRE",new(Id(1),"A"),new(Id(2),"B"),new(Id(3),"A"),new(Id(4),"B"));Assert.True(Run(rows,null,group).Valid);var c=Config();c.BalanceByClassification=true;Assert.False(Run(rows,c,group).Valid);group.Members=[new(Id(1),"A"),new(Id(2),"B"),new(Id(3),"B"),new(Id(4),"A")];Assert.True(Run(rows,c,group).Valid);}
    [Fact]public void InvalidManualIdsDuplicateIdsAndImbalanceNeverApplyPartially()
    {var rows=new[]{M(1,amount:5),M(2,"Processor","C",6,"Otra")};foreach(var group in new[]{Group("PRE",new(Id(1)),new(Id(2))),Group("PRE",new(Id(1)),new(Id(99))),Group("PRE",new(Id(1)),new(Id(1)))}){var result=Run(rows,null,group);Assert.False(result.Valid);Assert.All(result.Assignments,x=>Assert.Equal("Pending",x.State));}}
    [Fact]public void ConflictingPostIsPreservedWhenPreChangesAndIntegrityDetectsZeroOmissions()
    {var rows=new[]{M(1,amount:0),M(2,"Processor","C",0,"Descripción")};var r=Run(rows);Assert.False(ReconciliationEngine.CheckIntegrity(rows,[r.Assignments[0],r.Assignments[0]]));Assert.False(ReconciliationEngine.CheckIntegrity(rows,r.Assignments.Take(1).ToArray()));Assert.Throws<ValidationException>(()=>Run([rows[0],rows[0]]));}
    [Fact]public void ManualLegacyAmbiguityNeverSelectsArbitrarilyIncludingZero()
    {var p=Defaults.Imports().Single(x=>x.Kind==ImportKind.ManualPre);var data="fecha;clasif;usuario;descrip;pd;pc;ed;ec;obs\n02/01/2026;A;0001;Ignorada;0;0;5;0;Observación\n02/01/2026;A;0002;Ignorada;0;0;0;0;Cero\n";var rows=new[]{M(1,amount:5,day:2),M(2,amount:5,day:2),M(3,amount:0,day:2,reference:"0002"),M(4,"Processor","C",0,"Otra","0002",day:2)};var result=ManualFileParser.Parse(data,p,4,rows);Assert.Equal(2,result[0].Candidates.Length);Assert.Equal(2,result[1].Candidates.Length);Assert.All(result,x=>Assert.Contains("ambigua",x.Incidence));}
    [Fact]public void ExactLedgerConservesLargeOffsetsAndPreviousIdentities()
    {var rows=new[]{M(1,amount:99999999999999999999.12345678m,previous:true),M(2,amount:99999999999999999999.12345678m),M(3,amount:-99999999999999999999.12345678m)};var r=Run(rows);Assert.True(r.Integrity);Assert.Equal("99999999999999999999.12345678",r.Totals.Single(x=>x.State=="Pending").Amount);}
    [Fact]public void SyntheticGrowingVolumeMeasuresActualEngineWork()
    {
        var measurements=new List<object>();foreach(var volume in new[]{10000,100000,500000})
        {
            var rows=new EngineMovement[volume];for(var i=0;i<volume;i++)rows[i]=M(i+1,i%2==0?"Entity":"Processor",i%2==0?"D":"C",10,i%2==0?"Asiento":"Descripción",(i/2).ToString());var timer=Stopwatch.StartNew();var result=Run(rows);timer.Stop();Assert.True(result.Valid);Assert.Equal(volume,result.Assignments.Count(x=>x.State=="Automatic"));measurements.Add(new{Volume=volume,WallMs=timer.Elapsed.TotalMilliseconds,result.Timings,PeakWorkingSetBytes=Process.GetCurrentProcess().PeakWorkingSet64});
        }
        var output=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../tmp/package3-engine-performance.json"));Directory.CreateDirectory(Path.GetDirectoryName(output)!);File.WriteAllText(output,JsonSerializer.Serialize(measurements,new JsonSerializerOptions{WriteIndented=true}));
    }
}
