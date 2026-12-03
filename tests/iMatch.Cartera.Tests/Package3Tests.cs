using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using iMatch.Cartera.Core;
using iMatch.Cartera.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
namespace iMatch.Cartera.Tests;

[Collection("PostgreSQL")]
public sealed class Package3Tests(PackageFixture f)
{
    private sealed record Data(Guid Relation,Guid Period,Guid Version,Guid Draft,Dictionary<string,Guid> Ids);
    private async Task<Data> Arrange(IServiceProvider services,ClaimsPrincipal? actor=null,bool extra=false,int bulk=0)
    {
        actor??=f.AdminA;var c=services.GetRequiredService<ConfigurationService>();var imports=services.GetRequiredService<MovementImportService>();var engine=services.GetRequiredService<ReconciliationService>();var tag=Guid.NewGuid().ToString("N");
        var entity=await c.SavePartyAsync(actor,null,PartyKind.Entity,"Entidad sintética "+tag,true);var processor=await c.SavePartyAsync(actor,null,PartyKind.Processor,"Procesadora sintética "+tag,true);var relation=await c.CreateRelationAsync(actor,entity,processor,"TST","Motor sintético "+tag);var version=(await c.VersionsAsync(actor,relation)).Single();var config=EngineTests.Config();await c.SaveDraftAsync(actor,relation,version.Id,0,config);await c.PublishAsync(actor,relation,version.Id,1);var date=new DateOnly(2026,1,5);var period=await imports.CreatePeriodAsync(actor,relation,date,date.AddDays(-3),date);
        const string header="tipo;inicio;fin;descripción;referencia;monto\n";
        var entityRows="D;02/01/2026;02/01/2026;Asiento;AUTO;10\nC;02/01/2026;02/01/2026;Asiento;CANCEL;5\nD;02/01/2026;02/01/2026;Asiento;CANCEL;5\nD;02/01/2026;02/01/2026;Libre;MANUAL-E;3\nC;02/01/2026;02/01/2026;Cero;ZERO-E;0\n"+(extra?"D;02/01/2026;02/01/2026;Libre;OTHER;10\n":"");
        var processorRows="C;02/01/2030;02/01/2030;Descripción;AUTO;10\nC;02/01/2026;02/01/2026;Otra;MANUAL-P;3\nD;02/01/2026;02/01/2026;Cero;ZERO-P;0\n"+(extra?"C;02/01/2026;02/01/2026;Otra;ALT;10\n":"");
        if(bulk>0){entityRows=string.Concat(Enumerable.Range(1,bulk/2).Select(i=>$"D;02/01/2026;02/01/2026;Asiento;{i:D8};10\n"));processorRows=string.Concat(Enumerable.Range(1,bulk/2).Select(i=>$"C;02/01/2026;02/01/2026;Descripción;{i:D8};10\n"));}
        var files=new List<Guid>();foreach(var input in new[]{(ImportKind.Entity,entityRows),(ImportKind.Processor,processorRows)}){var result=await imports.ImportAsync(actor,relation,version.Id,period,input.Item1,"sintetico.csv",new MemoryStream(Encoding.UTF8.GetBytes(header+input.Item2)));Assert.Equal("Imported",result.Status);files.Add(result.Id);}
        if(bulk==0)foreach(var input in new[]{(ImportKind.InitialEntity,"D;01/01/2000;01/01/2000;Inicial;PREV-E;2\n"),(ImportKind.InitialProcessor,"C;01/01/2000;01/01/2000;Inicial;PREV-P;2\n")}){var result=await imports.ImportAsync(actor,relation,version.Id,period,input.Item1,"inicial.csv",new MemoryStream(Encoding.UTF8.GetBytes(header+input.Item2)));Assert.Equal("Imported",result.Status);files.Add(result.Id);}
        var draft=await engine.CreateAsync(actor,relation,period,version.Id,files.ToArray());await using var db=await services.GetRequiredService<AccessService>().OpenTenantAsync(actor,AppPermissions.Reconcile);var rows=await db.Movements.Where(x=>x.RelationId==relation&&x.Reference!="CANCEL").ToArrayAsync();var ids=rows.GroupBy(x=>x.Reference).ToDictionary(x=>x.Key,x=>x.First().Id);if(bulk==0){ids["AUTO-E"]=rows.Single(x=>x.Reference=="AUTO"&&x.Side=="Entity").Id;ids["AUTO-P"]=rows.Single(x=>x.Reference=="AUTO"&&x.Side=="Processor").Id;}return new(relation,period,version.Id,draft,ids);
    }
    private static ManualInstruction Group(Data d,string stage,params string[] references)=>new(){Stage=stage,Classification="Sintética",Observations="Prueba sintética",Members=references.Select(x=>new ManualSelection(d.Ids[x])).ToList()};
    [Fact]public async Task PersistedPipelinePrePostZeroTotalsRulesAndDurableReload()
    {
        await using var scope=f.App.Services.CreateAsyncScope();var s=await Arrange(scope.ServiceProvider);var service=scope.ServiceProvider.GetRequiredService<ReconciliationService>();var first=await service.GetAsync(f.OperatorA,s.Relation,s.Draft);Assert.Equal(1,first.Summary.AutomaticPairs);Assert.Equal(1,first.Summary.EntityCancellationPairs);Assert.Equal(6,first.Summary.PendingCount);Assert.Equal(2,first.Summary.PreviousCount);Assert.All(first.Files,x=>Assert.Null(x.Opening));
        await service.SaveGroupAsync(f.OperatorA,s.Relation,s.Draft,1,Group(s,"PRE","PREV-E","PREV-P"));await service.SaveGroupAsync(f.OperatorA,s.Relation,s.Draft,2,Group(s,"POST","MANUAL-E","MANUAL-P"));await service.SaveGroupAsync(f.OperatorA,s.Relation,s.Draft,3,Group(s,"POST","ZERO-E","ZERO-P"));
        var result=await service.GetAsync(f.OperatorA,s.Relation,s.Draft);Assert.Equal("Valid",result.Revision.State);Assert.Equal(0,result.Summary.PendingCount);Assert.Equal(1,result.Summary.PreGroups);Assert.Equal(2,result.Summary.PostGroups);Assert.True(result.Summary.Integrity);
        await using var fresh=f.App.WithWebHostBuilder(_=>{});await using var freshScope=fresh.Services.CreateAsyncScope();var reopened=await freshScope.ServiceProvider.GetRequiredService<ReconciliationService>().GetAsync(f.OperatorA,s.Relation,s.Draft);Assert.Equal(result.Revision.Fingerprint,reopened.Revision.Fingerprint);Assert.Equal(3,reopened.Instructions.Length);
        await using var db=await scope.ServiceProvider.GetRequiredService<AccessService>().OpenTenantAsync(f.OperatorA,AppPermissions.Reconcile);Assert.Equal(4,await db.PreliminaryRevisions.CountAsync(x=>x.DraftId==s.Draft));Assert.Equal(10,await db.PreliminaryItems.CountAsync(x=>x.RevisionId==result.Revision.Id));Assert.NotEmpty(await db.AuditEvents.Where(x=>x.Action=="preliminary.manual.saved").ToArrayAsync());
    }
    [Fact]public async Task PreRemovalRecalculatesAndRetainsConflictingPostUntilExplicitResolution()
    {
        await using var scope=f.App.Services.CreateAsyncScope();var s=await Arrange(scope.ServiceProvider,extra:true);var service=scope.ServiceProvider.GetRequiredService<ReconciliationService>();var pre=Group(s,"PRE","AUTO-E","ALT");await service.SaveGroupAsync(f.OperatorA,s.Relation,s.Draft,1,pre);var post=Group(s,"POST","OTHER","AUTO-P");await service.SaveGroupAsync(f.OperatorA,s.Relation,s.Draft,2,post);await service.RemoveGroupAsync(f.OperatorA,s.Relation,s.Draft,3,pre.Id);var result=await service.GetAsync(f.OperatorA,s.Relation,s.Draft);Assert.Equal("Conflict",result.Revision.State);Assert.Contains(result.Instructions,x=>x.Id==post.Id);Assert.Contains(result.Conflicts,x=>x.GroupId==post.Id);Assert.Equal(1,result.Summary.AutomaticPairs);await service.RemoveGroupAsync(f.OperatorA,s.Relation,s.Draft,4,post.Id);Assert.Equal("Valid",(await service.GetAsync(f.OperatorA,s.Relation,s.Draft)).Revision.State);
    }
    [Fact]public async Task InvalidGroupsAndAlreadyUsedIdsAreRejectedWithoutNewRevision()
    {
        await using var scope=f.App.Services.CreateAsyncScope();var s=await Arrange(scope.ServiceProvider);var service=scope.ServiceProvider.GetRequiredService<ReconciliationService>();await Assert.ThrowsAsync<ValidationException>(()=>service.SaveGroupAsync(f.OperatorA,s.Relation,s.Draft,1,Group(s,"POST","AUTO-E","AUTO-P")));await Assert.ThrowsAsync<ValidationException>(()=>service.SaveGroupAsync(f.OperatorA,s.Relation,s.Draft,1,Group(s,"PRE","MANUAL-E","ZERO-P")));await service.SaveGroupAsync(f.OperatorA,s.Relation,s.Draft,1,Group(s,"PRE","MANUAL-E","MANUAL-P"));await Assert.ThrowsAsync<ValidationException>(()=>service.SaveGroupAsync(f.OperatorA,s.Relation,s.Draft,2,Group(s,"PRE","MANUAL-E","MANUAL-P")));Assert.Equal(2,(await service.GetAsync(f.OperatorA,s.Relation,s.Draft)).Draft.Revision);
    }
    [Fact]public async Task ManualFileIsReviewedAppliedAtomicallyAndCannotBeReplayed()
    {
        await using var scope=f.App.Services.CreateAsyncScope();var s=await Arrange(scope.ServiceProvider);var service=scope.ServiceProvider.GetRequiredService<ReconciliationService>();var csv="fecha;clasif;usuario;descrip;pd;pc;ed;ec;obs\n02/01/2026;A;MANUAL-E;Ignorada;0;0;3;0;Sintética\n02/01/2026;A;MANUAL-P;Ignorada;0;3;0;0;Sintética\n";var review=await service.ReviewManualAsync(f.OperatorA,s.Relation,s.Draft,1,"POST","manual.csv",Encoding.UTF8.GetBytes(csv));Assert.Equal(1,(await service.GetAsync(f.OperatorA,s.Relation,s.Draft)).Draft.Revision);await service.ApplyManualAsync(f.OperatorA,s.Relation,s.Draft,1,review.Id,[]);var result=await service.GetAsync(f.OperatorA,s.Relation,s.Draft);Assert.Equal(1,result.Summary.PostGroups);Assert.Equal(review.Id,Assert.Single(result.Instructions).SourceReviewId);await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ApplyManualAsync(f.OperatorA,s.Relation,s.Draft,2,review.Id,[]));
        var invalid=csv.Replace("0;3;0;0;Sintética","0;2;0;0;Sintética");var bad=await service.ReviewManualAsync(f.OperatorA,s.Relation,s.Draft,2,"POST","invalido.csv",Encoding.UTF8.GetBytes(invalid));await Assert.ThrowsAsync<ValidationException>(()=>service.ApplyManualAsync(f.OperatorA,s.Relation,s.Draft,2,bad.Id,[]));Assert.Equal(2,(await service.GetAsync(f.OperatorA,s.Relation,s.Draft)).Draft.Revision);
    }
    [Fact]public async Task AmbiguousZeroFileNeedsExplicitIdsAndDuplicateChoicesCannotConsumeTwice()
    {
        await using var scope=f.App.Services.CreateAsyncScope();var s=await Arrange(scope.ServiceProvider);var service=scope.ServiceProvider.GetRequiredService<ReconciliationService>();var text="f;c;r;d;pd;pc;ed;ec;o\n02/01/2026;A;ZERO-E;Cero;0;0;0;0;\n02/01/2026;A;ZERO-P;Cero;0;0;0;0;\n";var review=await service.ReviewManualAsync(f.OperatorA,s.Relation,s.Draft,1,"POST","ceros.csv",Encoding.UTF8.GetBytes(text));await Assert.ThrowsAsync<ValidationException>(()=>service.ApplyManualAsync(f.OperatorA,s.Relation,s.Draft,1,review.Id,[]));await service.ApplyManualAsync(f.OperatorA,s.Relation,s.Draft,1,review.Id,new(){[2]=s.Ids["ZERO-E"],[3]=s.Ids["ZERO-P"]});Assert.Equal(1,(await service.GetAsync(f.OperatorA,s.Relation,s.Draft)).Summary.PostGroups);
    }
    [Fact]public async Task ConcurrentOperatorsDetectStaleRevisionAndDeterministicReprocessing()
    {
        await using var scope=f.App.Services.CreateAsyncScope();var s=await Arrange(scope.ServiceProvider);var service=scope.ServiceProvider.GetRequiredService<ReconciliationService>();var fingerprint=(await service.GetAsync(f.OperatorA,s.Relation,s.Draft)).Revision.Fingerprint;
        var secondOperator=await f.CreatePrincipalAsync("operador-concurrente-"+Guid.NewGuid().ToString("N")+"@ejemplo.test",f.TenantA,AppRoles.Operator);
        async Task<bool> Attempt(ClaimsPrincipal actor){try{await service.RecalculateAsync(actor,s.Relation,s.Draft,1);return true;}catch(ValidationException){return false;}}
        var attempts=await Task.WhenAll(Attempt(f.OperatorA),Attempt(secondOperator));Assert.Single(attempts,x=>x);var result=await service.GetAsync(f.OperatorA,s.Relation,s.Draft);Assert.Equal(2,result.Draft.Revision);Assert.Equal(fingerprint,result.Revision.Fingerprint);
    }
    [Fact]public async Task ConfigurationIsPinnedUntilExplicitVersionChangeAndInstructionsSurvive()
    {
        await using var scope=f.App.Services.CreateAsyncScope();var s=await Arrange(scope.ServiceProvider);var service=scope.ServiceProvider.GetRequiredService<ReconciliationService>();var config=scope.ServiceProvider.GetRequiredService<ConfigurationService>();var copied=await config.CopyAsync(f.AdminA,s.Relation,s.Version);var c=EngineTests.Config();c.Correspondences.Clear();await config.SaveDraftAsync(f.AdminA,s.Relation,copied,0,c);await config.PublishAsync(f.AdminA,s.Relation,copied,1);await service.RecalculateAsync(f.OperatorA,s.Relation,s.Draft,1);var pinned=await service.GetAsync(f.OperatorA,s.Relation,s.Draft);Assert.Equal(s.Version,pinned.Revision.ConfigurationId);Assert.Equal(1,pinned.Summary.AutomaticPairs);await service.RecalculateAsync(f.OperatorA,s.Relation,s.Draft,2,copied);var changed=await service.GetAsync(f.OperatorA,s.Relation,s.Draft);Assert.Equal(copied,changed.Revision.ConfigurationId);Assert.Equal(0,changed.Summary.AutomaticPairs);
    }
    [Fact]public async Task TenantRelationHostAndMovementBoundariesApplyToEveryOperation()
    {
        await using var scope=f.App.Services.CreateAsyncScope();var a=await Arrange(scope.ServiceProvider);var b=await Arrange(scope.ServiceProvider,f.AdminB);var other=await Arrange(scope.ServiceProvider);var service=scope.ServiceProvider.GetRequiredService<ReconciliationService>();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.GetAsync(f.AdminB,a.Relation,a.Draft));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.GetAsync(f.Host,a.Relation,a.Draft));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.GetAsync(f.OperatorA,other.Relation,a.Draft));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.RecalculateAsync(f.AdminB,a.Relation,a.Draft,1));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.SelectionAsync(f.OperatorA,a.Relation,a.Draft,[b.Ids["MANUAL-E"]]));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.SaveGroupAsync(f.OperatorA,a.Relation,a.Draft,1,Group(b,"PRE","MANUAL-E","MANUAL-P")));
        await using var closed=await scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();Assert.Empty(await closed.ReconciliationDrafts.ToArrayAsync());Assert.Empty(await closed.PreliminaryItems.ToArrayAsync());
    }
    [Fact]public async Task DatabaseFailureDuringCopyRollsBackRevisionItemsHeadAndAudit()
    {
        await using var scope=f.App.Services.CreateAsyncScope();var s=await Arrange(scope.ServiceProvider);var service=scope.ServiceProvider.GetRequiredService<ReconciliationService>();var prior=await service.GetAsync(f.OperatorA,s.Relation,s.Draft);var name="synthetic_"+Guid.NewGuid().ToString("N");await using var connection=new NpgsqlConnection(f.MigrationConnection);await connection.OpenAsync();
        // The generated identifier and UUID are exclusively synthetic, never browser input.
        await using(var setup=new NpgsqlCommand($"CREATE FUNCTION cartera.{name}() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.\"MovementId\"='{s.Ids["MANUAL-E"]}'::uuid THEN RAISE EXCEPTION 'Synthetic COPY failure'; END IF; RETURN NEW; END $$; CREATE TRIGGER {name} BEFORE INSERT ON cartera.\"PreliminaryItems\" FOR EACH ROW EXECUTE FUNCTION cartera.{name}();",connection))await setup.ExecuteNonQueryAsync();
        try{await Assert.ThrowsAsync<PostgresException>(()=>service.RecalculateAsync(f.OperatorA,s.Relation,s.Draft,1));var after=await service.GetAsync(f.OperatorA,s.Relation,s.Draft);Assert.Equal(prior.Revision.Id,after.Revision.Id);await using var db=await scope.ServiceProvider.GetRequiredService<AccessService>().OpenTenantAsync(f.OperatorA,AppPermissions.Reconcile);Assert.Equal(1,await db.PreliminaryRevisions.CountAsync(x=>x.DraftId==s.Draft));Assert.Equal(10,await db.PreliminaryItems.CountAsync(x=>x.RevisionId==prior.Revision.Id));}
        finally{await using var cleanup=new NpgsqlCommand($"DROP TRIGGER {name} ON cartera.\"PreliminaryItems\"; DROP FUNCTION cartera.{name}();",connection);await cleanup.ExecuteNonQueryAsync();}
    }
    [Fact]public async Task FullRevisionIsImmutableInDatabaseAndBulkPersistenceIsMeasured()
    {
        await using var scope=f.App.Services.CreateAsyncScope();var s=await Arrange(scope.ServiceProvider,bulk:10000);var service=scope.ServiceProvider.GetRequiredService<ReconciliationService>();var result=await service.GetAsync(f.OperatorA,s.Relation,s.Draft);Assert.Equal(5000,result.Summary.AutomaticPairs);
        await using var connection=new NpgsqlConnection(f.AppConnection);await connection.OpenAsync();await using var change=new NpgsqlCommand("UPDATE cartera.\"PreliminaryRevisions\" SET \"Fingerprint\"='alterado' WHERE \"Id\"=@id",connection);change.Parameters.AddWithValue("id",result.Revision.Id);Assert.Equal("23514",(await Assert.ThrowsAsync<PostgresException>(()=>change.ExecuteNonQueryAsync())).SqlState);
        var output=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../tmp/package3-database-performance.json"));File.WriteAllText(output,result.Revision.TimingsJson);
    }
    [Fact]public async Task MovementQueriesTranslateFiltersAvailabilityOrderingAndGroupDetailInPostgres()
    {
        await using var scope=f.App.Services.CreateAsyncScope();var s=await Arrange(scope.ServiceProvider);var service=scope.ServiceProvider.GetRequiredService<ReconciliationService>();
        var pre=await service.MovementsAsync(f.OperatorA,s.Relation,s.Draft,"Entity",new(){Reference="AUTO",Nature="D",Amount=10,From=new(2026,1,1),To=new(2026,1,5),Sort="Amount"},stage:"PRE");Assert.Equal(1,pre.Count);Assert.Equal("Automatic",Assert.Single(pre.Rows).State);
        var post=await service.MovementsAsync(f.OperatorA,s.Relation,s.Draft,"Entity",new(){Reference="AUTO"},stage:"POST");Assert.Empty(post.Rows);
        var group=await service.MovementsAsync(f.OperatorA,s.Relation,s.Draft,"",new(),groupId:pre.Rows[0].GroupId);Assert.Equal(2,group.Count);Assert.All(group.Rows,x=>Assert.Equal("Automatic",x.State));
        var previous=await service.MovementsAsync(f.OperatorA,s.Relation,s.Draft,"Entity",new(){Previous=true,Sort="Reference"});Assert.Equal(s.Ids["PREV-E"],Assert.Single(previous.Rows).Movement.Id);
        var none=await service.MovementsAsync(f.OperatorA,s.Relation,s.Draft,"Entity",new(){Classification="No existe"},page:1);Assert.Empty(none.Rows);
    }
    [Fact]public async Task EditingImportedGroupPreservesOriginalProvenanceAndDownloadScope()
    {
        await using var scope=f.App.Services.CreateAsyncScope();var s=await Arrange(scope.ServiceProvider);var service=scope.ServiceProvider.GetRequiredService<ReconciliationService>();var text="f;c;r;d;pd;pc;ed;ec;o\n02/01/2026;A;MANUAL-E;Ignorada;0;0;3;0;Nota\n02/01/2026;A;MANUAL-P;Ignorada;0;3;0;0;Nota\n";var review=await service.ReviewManualAsync(f.OperatorA,s.Relation,s.Draft,1,"POST","manual.csv",Encoding.UTF8.GetBytes(text));await service.ApplyManualAsync(f.OperatorA,s.Relation,s.Draft,1,review.Id,[]);var group=Assert.Single((await service.GetAsync(f.OperatorA,s.Relation,s.Draft)).Instructions);group.Observations="Editado explícitamente";group.SourceReviewId=Guid.NewGuid();await service.SaveGroupAsync(f.OperatorA,s.Relation,s.Draft,2,group);Assert.Equal(review.Id,Assert.Single((await service.GetAsync(f.OperatorA,s.Relation,s.Draft)).Instructions).SourceReviewId);var original=await service.ManualOriginalAsync(f.OperatorA,s.Relation,s.Draft,review.Id);Assert.Equal(Encoding.UTF8.GetBytes(text),await File.ReadAllBytesAsync(original.Path));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ManualOriginalAsync(f.AdminB,s.Relation,s.Draft,review.Id));await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.ManualOriginalAsync(f.Host,s.Relation,s.Draft,review.Id));
    }
}
