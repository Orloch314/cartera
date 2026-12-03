using iMatch.Cartera.Core;
using Microsoft.EntityFrameworkCore;

namespace iMatch.Cartera.Infrastructure;

public abstract class TenantRecord : ITenantOwned
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
}
public sealed class FinancialParty : TenantRecord
{
    public PartyKind Kind { get; set; }
    public string Name { get; set; } = "";
    public bool Active { get; set; } = true;
}
public sealed class ReconciliationRelation : TenantRecord
{
    public Guid EntityId { get; set; }
    public Guid ProcessorId { get; set; }
    public string Name { get; set; } = "";
    public string Currency { get; set; } = "";
    public bool Active { get; set; } = true;
}
public sealed class ConfigurationVersion : TenantRecord
{
    public Guid RelationId { get; set; }
    public int Number { get; set; }
    public string State { get; set; } = "Draft";
    public string ConfigurationJson { get; set; } = new RelationConfiguration().ToJson();
    public int Revision { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? PublishedBy { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
}
public sealed class OperationalPeriod : TenantRecord
{
    public Guid RelationId { get; set; }
    public DateOnly ReconciliationDate { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
public sealed class ImportedFile : TenantRecord
{
    public Guid RelationId { get; set; }
    public Guid VersionId { get; set; }
    public Guid PeriodId { get; set; }
    public ImportKind Kind { get; set; }
    public string OriginalName { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long Bytes { get; set; }
    public string ActorId { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string Status { get; set; } = "Receiving";
    public int? DeclaredCount { get; set; }
    public int RowCount { get; set; }
    public decimal? OpeningBalance { get; set; }
    public decimal? ClosingBalance { get; set; }
    public decimal Debits { get; set; }
    public decimal Credits { get; set; }
    public decimal? ComputedClosing { get; set; }
    public decimal? BalanceDifference { get; set; }
    public string ErrorsJson { get; set; } = "[]";
    public string WarningsJson { get; set; } = "[]";
}
public sealed class NormalizedMovement : TenantRecord
{
    public Guid RelationId { get; set; }
    public Guid FileId { get; set; }
    public int SourceRow { get; set; }
    public string Side { get; set; } = "";
    public string Nature { get; set; } = "";
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string RawDescription { get; set; } = "";
    public string Description { get; set; } = "";
    public string RawReference { get; set; } = "";
    public string Reference { get; set; } = "";
    public string RawAmount { get; set; } = "";
    public decimal Amount { get; set; }
    public bool InitialPending { get; set; }
}
// Prepared for P4. No endpoint confirms an adjustment or snapshot in P2.
public sealed class BalanceAdjustment : TenantRecord
{
    public Guid RelationId { get; set; }
    public Guid FileId { get; set; }
    public decimal? InformedOpening { get; set; }
    public decimal ProposedOpening { get; set; }
    public string Reason { get; set; } = "";
    public string RequestedBy { get; set; } = "";
    public string? AuthorizedBy { get; set; }
    public DateTimeOffset? AuthorizedAtUtc { get; set; }
}
public sealed class BalanceSnapshot : TenantRecord
{
    public Guid RelationId { get; set; }
    public Guid PeriodId { get; set; }
    public Guid VersionId { get; set; }
    public decimal? OpeningBalance { get; set; }
    public decimal ClosingBalance { get; set; }
    public string MovementIdsJson { get; set; } = "[]";
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

internal static class ImportModelMapping
{
    internal static void Configure(ModelBuilder b, ApplicationDbContext db)
    {
        Owned<FinancialParty>(b, db); Owned<ReconciliationRelation>(b, db); Owned<ConfigurationVersion>(b, db);
        Owned<OperationalPeriod>(b, db); Owned<ImportedFile>(b, db); Owned<NormalizedMovement>(b, db);
        Owned<BalanceAdjustment>(b, db); Owned<BalanceSnapshot>(b, db);
        b.Entity<FinancialParty>().Property(x => x.Kind).HasConversion<string>();
        b.Entity<FinancialParty>().Property(x => x.Name).HasMaxLength(160);
        b.Entity<FinancialParty>().HasIndex(x => new { x.TenantId, x.Kind, x.Name }).IsUnique();
        var r = b.Entity<ReconciliationRelation>();
        r.Property(x => x.Name).HasMaxLength(160); r.Property(x => x.Currency).HasMaxLength(12);
        r.HasOne<FinancialParty>().WithMany().HasForeignKey(x => new { x.TenantId, x.EntityId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        r.HasOne<FinancialParty>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProcessorId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        r.HasIndex(x => new { x.TenantId, x.EntityId, x.ProcessorId, x.Currency }).IsUnique();
        Relation<ConfigurationVersion>(b); Relation<OperationalPeriod>(b); Relation<ImportedFile>(b); Relation<NormalizedMovement>(b); Relation<BalanceAdjustment>(b); Relation<BalanceSnapshot>(b);
        b.Entity<ConfigurationVersion>().HasAlternateKey(x => new { x.TenantId, x.RelationId, x.Id });
        b.Entity<ConfigurationVersion>().HasIndex(x => new { x.TenantId, x.RelationId, x.Number }).IsUnique();
        b.Entity<ConfigurationVersion>().Property(x => x.ConfigurationJson).HasColumnType("jsonb");
        b.Entity<ConfigurationVersion>().Property(x => x.Revision).IsConcurrencyToken();
        b.Entity<ConfigurationVersion>().ToTable(t => t.HasCheckConstraint("CK_VersionState", "\"State\" IN ('Draft','Published')"));
        b.Entity<OperationalPeriod>().HasAlternateKey(x => new { x.TenantId, x.RelationId, x.Id });
        b.Entity<OperationalPeriod>().ToTable(t => t.HasCheckConstraint("CK_PeriodDates", "\"StartDate\" <= \"EndDate\""));
        var f = b.Entity<ImportedFile>(); f.Property(x => x.Kind).HasConversion<string>();
        f.HasAlternateKey(x => new { x.TenantId, x.RelationId, x.Id });
        f.HasOne<ConfigurationVersion>().WithMany().HasForeignKey(x => new { x.TenantId, x.RelationId, x.VersionId }).HasPrincipalKey(x => new { x.TenantId, x.RelationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        f.HasOne<OperationalPeriod>().WithMany().HasForeignKey(x => new { x.TenantId, x.RelationId, x.PeriodId }).HasPrincipalKey(x => new { x.TenantId, x.RelationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        f.HasIndex(x => new { x.TenantId, x.RelationId, x.Kind, x.Sha256 }).IsUnique().HasFilter("\"Status\" = 'Imported'");
        f.HasIndex(x => new { x.TenantId, x.RelationId, x.Kind }).IsUnique().HasFilter("\"Status\" = 'Imported' AND \"Kind\" IN ('InitialEntity','InitialProcessor')");
        f.Property(x => x.ErrorsJson).HasColumnType("jsonb"); f.Property(x => x.WarningsJson).HasColumnType("jsonb");
        b.Entity<NormalizedMovement>().HasOne<ImportedFile>().WithMany().HasForeignKey(x => new { x.TenantId, x.RelationId, x.FileId }).HasPrincipalKey(x => new { x.TenantId, x.RelationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.Entity<NormalizedMovement>().HasIndex(x => new { x.FileId, x.SourceRow }).IsUnique();
        b.Entity<NormalizedMovement>().HasIndex(x => new { x.TenantId, x.RelationId, x.StartDate });
        b.Entity<NormalizedMovement>().ToTable(t => t.HasCheckConstraint("CK_MovementNature", "\"Nature\" IN ('C','D') AND \"Side\" IN ('Entity','Processor')"));
        b.Entity<BalanceAdjustment>().HasOne<ImportedFile>().WithMany().HasForeignKey(x => new { x.TenantId, x.RelationId, x.FileId }).HasPrincipalKey(x => new { x.TenantId, x.RelationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.Entity<BalanceSnapshot>().HasOne<ConfigurationVersion>().WithMany().HasForeignKey(x => new { x.TenantId, x.RelationId, x.VersionId }).HasPrincipalKey(x => new { x.TenantId, x.RelationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.Entity<BalanceSnapshot>().HasOne<OperationalPeriod>().WithMany().HasForeignKey(x => new { x.TenantId, x.RelationId, x.PeriodId }).HasPrincipalKey(x => new { x.TenantId, x.RelationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.Entity<BalanceSnapshot>().Property(x => x.MovementIdsJson).HasColumnType("jsonb");
        foreach (var entity in b.Model.GetEntityTypes().Where(x => typeof(TenantRecord).IsAssignableFrom(x.ClrType)))
            foreach (var p in entity.GetProperties().Where(x => x.ClrType == typeof(decimal) || x.ClrType == typeof(decimal?))) { p.SetPrecision(28); p.SetScale(8); }
    }
    private static void Owned<T>(ModelBuilder b, ApplicationDbContext db) where T : TenantRecord
    { var e = b.Entity<T>(); e.HasBaseType((Type?)null); e.HasKey(x => x.Id); e.HasAlternateKey(x => new { x.TenantId, x.Id }); e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict); e.HasQueryFilter(x => db.ScopeTenantId != null && x.TenantId == db.ScopeTenantId); }
    private static void Relation<T>(ModelBuilder b) where T : TenantRecord => b.Entity<T>().HasOne<ReconciliationRelation>().WithMany().HasForeignKey("TenantId", "RelationId").HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
}
