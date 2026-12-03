using Microsoft.EntityFrameworkCore;

namespace iMatch.Cartera.Infrastructure;

public sealed class ReconciliationDraft:TenantRecord
{
    public Guid RelationId {get;set;}
    public Guid PeriodId {get;set;}
    public int Revision {get;set;}
    public Guid? CurrentRevisionId {get;set;}
}
public sealed class PreliminaryRevision:TenantRecord
{
    public Guid RelationId {get;set;}
    public Guid DraftId {get;set;}
    public Guid ConfigurationId {get;set;}
    public int Number {get;set;}
    public string State {get;set;}="Building";
    public string ActorId {get;set;}="";
    public DateTimeOffset CreatedAtUtc {get;set;}=DateTimeOffset.UtcNow;
    public string FilesJson {get;set;}="[]";
    public string InstructionsJson {get;set;}="[]";
    public string SummaryJson {get;set;}="{}";
    public string ConflictsJson {get;set;}="[]";
    public string TimingsJson {get;set;}="{}";
    public string Fingerprint {get;set;}="";
    public string EngineVersion {get;set;}="";
    public Guid? PreviousSnapshotId{get;set;}
    public long PositionGeneration{get;set;}
    public string InputFilesJson{get;set;}="null";
}
public sealed class PreliminaryItem:TenantRecord
{
    public Guid RelationId {get;set;}
    public Guid RevisionId {get;set;}
    public Guid MovementId {get;set;}
    public string State {get;set;}="Pending";
    public Guid? GroupId {get;set;}
    public string Rule {get;set;}="";
    public string Classification {get;set;}="";
    public bool Previous{get;set;}
}
public sealed class ManualFileReview:TenantRecord
{
    public Guid RelationId {get;set;}
    public Guid DraftId {get;set;}
    public int SourceRevision {get;set;}
    public string Stage {get;set;}="PRE";
    public string ActorId {get;set;}="";
    public DateTimeOffset CreatedAtUtc {get;set;}=DateTimeOffset.UtcNow;
    public string OriginalName {get;set;}="";
    public string Sha256 {get;set;}="";
    public string RowsJson {get;set;}="[]";
    public string Status {get;set;}="Review";
    public Guid? AppliedRevisionId {get;set;}
}
internal static class ReconciliationMapping
{
    internal static void Configure(ModelBuilder b,ApplicationDbContext db)
    {
        Owned<ReconciliationDraft>(b,db);Owned<PreliminaryRevision>(b,db);Owned<PreliminaryItem>(b,db);Owned<ManualFileReview>(b,db);
        b.Entity<ReconciliationDraft>().HasIndex(x=>new{x.TenantId,x.RelationId,x.PeriodId}).IsUnique();
        b.Entity<ReconciliationDraft>().Property(x=>x.Revision).IsConcurrencyToken();
        b.Entity<ReconciliationDraft>().HasOne<OperationalPeriod>().WithMany().HasForeignKey(x=>new{x.TenantId,x.RelationId,x.PeriodId}).HasPrincipalKey(x=>new{x.TenantId,x.RelationId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        b.Entity<PreliminaryRevision>().HasOne<ReconciliationDraft>().WithMany().HasForeignKey(x=>new{x.TenantId,x.RelationId,x.DraftId}).HasPrincipalKey(x=>new{x.TenantId,x.RelationId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        b.Entity<PreliminaryRevision>().HasIndex(x=>new{x.DraftId,x.Number}).IsUnique();
        b.Entity<PreliminaryRevision>().HasOne<ConfigurationVersion>().WithMany().HasForeignKey(x=>new{x.TenantId,x.RelationId,x.ConfigurationId}).HasPrincipalKey(x=>new{x.TenantId,x.RelationId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        b.Entity<PreliminaryRevision>().HasAlternateKey(x=>new{x.TenantId,x.RelationId,x.DraftId,x.Id});
        b.Entity<ReconciliationDraft>().HasOne<PreliminaryRevision>().WithMany().HasForeignKey(x=>new{x.TenantId,x.RelationId,x.Id,x.CurrentRevisionId}).HasPrincipalKey(x=>new{x.TenantId,x.RelationId,x.DraftId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        b.Entity<PreliminaryRevision>().ToTable(t=>t.HasCheckConstraint("CK_PreliminaryState","\"State\" IN ('Building','Valid','Conflict')"));
        foreach(var name in new[]{"FilesJson","InstructionsJson","SummaryJson","ConflictsJson","TimingsJson"})b.Entity<PreliminaryRevision>().Property(name).HasColumnType("jsonb");
        b.Entity<PreliminaryRevision>().Property(x=>x.InputFilesJson).HasColumnType("jsonb").HasDefaultValueSql("'null'::jsonb");
        b.Entity<PreliminaryItem>().HasOne<PreliminaryRevision>().WithMany().HasForeignKey(x=>new{x.TenantId,x.RelationId,x.RevisionId}).HasPrincipalKey(x=>new{x.TenantId,x.RelationId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        b.Entity<NormalizedMovement>().HasAlternateKey(x=>new{x.TenantId,x.RelationId,x.Id});
        b.Entity<PreliminaryItem>().HasOne<NormalizedMovement>().WithMany().HasForeignKey(x=>new{x.TenantId,x.RelationId,x.MovementId}).HasPrincipalKey(x=>new{x.TenantId,x.RelationId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        b.Entity<PreliminaryItem>().HasIndex(x=>new{x.RevisionId,x.MovementId}).IsUnique();
        b.Entity<PreliminaryItem>().HasIndex(x=>new{x.RevisionId,x.State,x.GroupId});
        b.Entity<PreliminaryItem>().ToTable(t=>t.HasCheckConstraint("CK_PreliminaryItemState","\"State\" IN ('Automatic','Canceled','ManualPRE','ManualPOST','Pending')"));
        b.Entity<ManualFileReview>().HasOne<ReconciliationDraft>().WithMany().HasForeignKey(x=>new{x.TenantId,x.RelationId,x.DraftId}).HasPrincipalKey(x=>new{x.TenantId,x.RelationId,x.Id}).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ManualFileReview>().Property(x=>x.RowsJson).HasColumnType("jsonb");
        b.Entity<ManualFileReview>().Property(x=>x.Status).IsConcurrencyToken();
        b.Entity<ManualFileReview>().HasOne<PreliminaryRevision>().WithMany().HasForeignKey(x=>new{x.TenantId,x.RelationId,x.DraftId,x.AppliedRevisionId}).HasPrincipalKey(x=>new{x.TenantId,x.RelationId,x.DraftId,x.Id}).OnDelete(DeleteBehavior.Restrict);
    }
    private static void Owned<T>(ModelBuilder b,ApplicationDbContext db) where T:TenantRecord
    {var e=b.Entity<T>();e.HasBaseType((Type?)null);e.HasKey(x=>x.Id);e.HasAlternateKey("TenantId","RelationId","Id");e.HasOne<ReconciliationRelation>().WithMany().HasForeignKey("TenantId","RelationId").HasPrincipalKey(x=>new{x.TenantId,x.Id}).OnDelete(DeleteBehavior.Restrict);e.HasQueryFilter(x=>db.ScopeTenantId!=null&&x.TenantId==db.ScopeTenantId);}
}
