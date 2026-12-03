using Microsoft.EntityFrameworkCore;
namespace iMatch.Cartera.Infrastructure;

public sealed class RelationPosition:TenantRecord
{
    public Guid RelationId{get;set;}
    public Guid? SnapshotId{get;set;}
    public long Generation{get;set;}
    public string InitialFilesJson{get;set;}="[]";
}
public sealed class SettlementProcess:TenantRecord
{
    public Guid RelationId{get;set;} public Guid DraftId{get;set;} public Guid RevisionId{get;set;}
    public int ControlRevision{get;set;}
    public string State{get;set;}="Preliminary";
    public string DifferenceTreatment{get;set;}="";
    public bool OriginalExports{get;set;}=true;
    public Guid? SnapshotId{get;set;} public Guid? ReprocessesSnapshotId{get;set;}
}
public sealed class ClosingSnapshot:TenantRecord
{
    public Guid RelationId{get;set;} public Guid DraftId{get;set;} public Guid RevisionId{get;set;} public Guid ConfigurationId{get;set;}
    public Guid? PreviousSnapshotId{get;set;} public Guid? ReprocessesSnapshotId{get;set;}
    public Guid? AuthorizationId{get;set;}
    public long PositionGeneration{get;set;}
    public string RelationName{get;set;}="";public string EntityName{get;set;}="";public string ProcessorName{get;set;}="";public string Currency{get;set;}="";
    public DateOnly ReconciliationDate{get;set;}public DateOnly StartDate{get;set;}public DateOnly EndDate{get;set;}
    public string OperatorId{get;set;}="";public string ActorId{get;set;}="";public DateTimeOffset ConfirmedAtUtc{get;set;}=DateTimeOffset.UtcNow;
    public string Fingerprint{get;set;}="";
    public string BalancesJson{get;set;}="[]";public string ChangesJson{get;set;}="[]";public string ProfilesJson{get;set;}="[]";public string NamesJson{get;set;}="{}";
    public string Treatment{get;set;}="";public bool OriginalExports{get;set;}
}
public sealed class OperatingBalanceChange:TenantRecord
{
    public Guid RelationId{get;set;}public Guid DraftId{get;set;}public Guid RevisionId{get;set;}
    public int Sequence{get;set;}public string Side{get;set;}="Entity";public string Field{get;set;}="Opening";
    public decimal? Before{get;set;}public decimal After{get;set;}public decimal? Difference{get;set;}
    public string Reason{get;set;}="";public string ActorId{get;set;}="";public DateTimeOffset OccurredAtUtc{get;set;}=DateTimeOffset.UtcNow;
}
public sealed class SettlementAuthorization:TenantRecord
{
    public Guid RelationId{get;set;}public Guid DraftId{get;set;}public Guid RevisionId{get;set;}public Guid? SnapshotId{get;set;}
    public string Kind{get;set;}="Confirm";public int ControlRevision{get;set;}public long PositionGeneration{get;set;}
    public string Fingerprint{get;set;}="";public string RequesterId{get;set;}="";public DateTimeOffset RequestedAtUtc{get;set;}=DateTimeOffset.UtcNow;
    public string State{get;set;}="Pending";public string RequestReason{get;set;}="";public string? DecidedBy{get;set;}public DateTimeOffset? DecidedAtUtc{get;set;}public string DecisionReason{get;set;}="";
}
public sealed class SettlementReversal:TenantRecord
{
    public Guid RelationId{get;set;}public Guid SnapshotId{get;set;}public Guid? AuthorizationId{get;set;}public long PositionGeneration{get;set;}
    public string ActorId{get;set;}="";public string Reason{get;set;}="";public DateTimeOffset OccurredAtUtc{get;set;}=DateTimeOffset.UtcNow;
}
public sealed class ExportBatch:TenantRecord
{
    public Guid RelationId{get;set;}public Guid SnapshotId{get;set;}public Guid? AlternativeConfigurationId{get;set;}
    public string ProfileKey{get;set;}="original";public string State{get;set;}="Pending";public string ActorId{get;set;}="";
    public DateTimeOffset CreatedAtUtc{get;set;}=DateTimeOffset.UtcNow;public DateTimeOffset? FinishedAtUtc{get;set;}public string Error{get;set;}="";
}
public sealed class ExportArtifact:TenantRecord
{
    public Guid RelationId{get;set;}public Guid SnapshotId{get;set;}public Guid BatchId{get;set;}
    public string DataSet{get;set;}="";public string ProfileName{get;set;}="";public Guid ConfigurationId{get;set;}
    public string Name{get;set;}="";public long Bytes{get;set;}public string Sha256{get;set;}="";
    public DateTimeOffset GeneratedAtUtc{get;set;}=DateTimeOffset.UtcNow;public string ActorId{get;set;}="";
}

internal static class SettlementMapping
{
    internal static void Configure(ModelBuilder b,ApplicationDbContext db)
    {
        Owned<RelationPosition>(b,db);Owned<SettlementProcess>(b,db);Owned<ClosingSnapshot>(b,db);Owned<OperatingBalanceChange>(b,db);
        Owned<SettlementAuthorization>(b,db);Owned<SettlementReversal>(b,db);Owned<ExportBatch>(b,db);Owned<ExportArtifact>(b,db);
        b.Entity<RelationPosition>().HasIndex(x=>new{x.TenantId,x.RelationId}).IsUnique();b.Entity<RelationPosition>().Property(x=>x.Generation).IsConcurrencyToken();
        b.Entity<RelationPosition>().HasOne<ClosingSnapshot>().WithMany().HasForeignKey(x=>new{x.TenantId,x.RelationId,x.SnapshotId}).HasPrincipalKey(x=>new{x.TenantId,x.RelationId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        b.Entity<RelationPosition>().Property(x=>x.InitialFilesJson).HasColumnType("jsonb");
        b.Entity<SettlementProcess>().HasIndex(x=>new{x.TenantId,x.RelationId,x.DraftId}).IsUnique();b.Entity<SettlementProcess>().Property(x=>x.ControlRevision).IsConcurrencyToken();
        Draft<SettlementProcess>(b);Draft<ClosingSnapshot>(b);Draft<OperatingBalanceChange>(b);Draft<SettlementAuthorization>(b);
        Revision<SettlementProcess>(b);Revision<ClosingSnapshot>(b);Revision<OperatingBalanceChange>(b);Revision<SettlementAuthorization>(b);
        Snapshot<SettlementReversal>(b);Snapshot<ExportBatch>(b);Snapshot<ExportArtifact>(b);
        b.Entity<ClosingSnapshot>().HasIndex(x=>new{x.TenantId,x.RelationId,x.RevisionId}).IsUnique();
        b.Entity<ClosingSnapshot>().HasIndex(x=>new{x.TenantId,x.RelationId,x.StartDate,x.EndDate});
        b.Entity<ClosingSnapshot>().HasOne<ClosingSnapshot>().WithMany().HasForeignKey(x=>new{x.TenantId,x.RelationId,x.PreviousSnapshotId}).HasPrincipalKey(x=>new{x.TenantId,x.RelationId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ClosingSnapshot>().HasOne<ConfigurationVersion>().WithMany().HasForeignKey(x=>new{x.TenantId,x.RelationId,x.ConfigurationId}).HasPrincipalKey(x=>new{x.TenantId,x.RelationId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        foreach(var name in new[]{"BalancesJson","ChangesJson","ProfilesJson","NamesJson"})b.Entity<ClosingSnapshot>().Property(name).HasColumnType("jsonb");
        b.Entity<SettlementReversal>().HasIndex(x=>new{x.TenantId,x.RelationId,x.SnapshotId}).IsUnique();
        b.Entity<SettlementAuthorization>().HasIndex(x=>new{x.TenantId,x.RelationId,x.DraftId,x.Kind}).IsUnique().HasFilter("\"State\" = 'Pending'");
        b.Entity<SettlementAuthorization>().Property(x=>x.State).IsConcurrencyToken();
        b.Entity<ExportBatch>().HasIndex(x=>new{x.SnapshotId,x.ProfileKey}).IsUnique().HasFilter("\"State\" = 'Generating'");
        b.Entity<ExportBatch>().Property(x=>x.State).IsConcurrencyToken();
        b.Entity<ExportArtifact>().HasOne<ExportBatch>().WithMany().HasForeignKey(x=>new{x.TenantId,x.RelationId,x.BatchId}).HasPrincipalKey(x=>new{x.TenantId,x.RelationId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ExportArtifact>().HasIndex(x=>new{x.SnapshotId,x.BatchId,x.Name}).IsUnique();
        foreach(var p in b.Entity<OperatingBalanceChange>().Metadata.GetProperties().Where(x=>x.ClrType==typeof(decimal)||x.ClrType==typeof(decimal?))){p.SetPrecision(28);p.SetScale(8);}
        b.Entity<PreliminaryRevision>().HasOne<ClosingSnapshot>().WithMany().HasForeignKey(x=>new{x.TenantId,x.RelationId,x.PreviousSnapshotId}).HasPrincipalKey(x=>new{x.TenantId,x.RelationId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        foreach(var type in new[]{typeof(ClosingSnapshot),typeof(SettlementReversal),typeof(SettlementAuthorization),typeof(OperatingBalanceChange),typeof(ExportBatch)})
            b.Entity(type).HasIndex("TenantId","RelationId");
    }
    private static void Owned<T>(ModelBuilder b,ApplicationDbContext db) where T:TenantRecord
    {var e=b.Entity<T>();e.HasBaseType((Type?)null);e.HasKey(x=>x.Id);e.HasAlternateKey("TenantId","RelationId","Id");e.HasOne<ReconciliationRelation>().WithMany().HasForeignKey("TenantId","RelationId").HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);e.HasQueryFilter(x=>db.ScopeTenantId!=null&&x.TenantId==db.ScopeTenantId);}
    private static void Draft<T>(ModelBuilder b)where T:TenantRecord=>b.Entity<T>().HasOne<ReconciliationDraft>().WithMany().HasForeignKey("TenantId","RelationId","DraftId").HasPrincipalKey(x=>new{x.TenantId,x.RelationId,x.Id}).OnDelete(DeleteBehavior.Restrict);
    private static void Revision<T>(ModelBuilder b)where T:TenantRecord=>b.Entity<T>().HasOne<PreliminaryRevision>().WithMany().HasForeignKey("TenantId","RelationId","DraftId","RevisionId").HasPrincipalKey(x=>new{x.TenantId,x.RelationId,x.DraftId,x.Id}).OnDelete(DeleteBehavior.Restrict);
    private static void Snapshot<T>(ModelBuilder b)where T:TenantRecord=>b.Entity<T>().HasOne<ClosingSnapshot>().WithMany().HasForeignKey("TenantId","RelationId","SnapshotId").HasPrincipalKey(x=>new{x.TenantId,x.RelationId,x.Id}).OnDelete(DeleteBehavior.Restrict);
}
