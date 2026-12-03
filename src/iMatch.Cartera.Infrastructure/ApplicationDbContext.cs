using iMatch.Cartera.Core;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace iMatch.Cartera.Infrastructure;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    // Sin un ámbito validado los filtros no devuelven filas operativas.
    public Guid? ScopeTenantId { get; set; }
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<TenantSettings> TenantSettings => Set<TenantSettings>();
    public DbSet<SmtpConfiguration> SmtpConfigurations => Set<SmtpConfiguration>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<HostAuditEvent> HostAuditEvents => Set<HostAuditEvent>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<FinancialParty> FinancialParties => Set<FinancialParty>();
    public DbSet<ReconciliationRelation> Relations => Set<ReconciliationRelation>();
    public DbSet<ConfigurationVersion> ConfigurationVersions => Set<ConfigurationVersion>();
    public DbSet<OperationalPeriod> Periods => Set<OperationalPeriod>();
    public DbSet<ImportedFile> ImportedFiles => Set<ImportedFile>();
    public DbSet<NormalizedMovement> Movements => Set<NormalizedMovement>();
    public DbSet<ReconciliationDraft> ReconciliationDrafts=>Set<ReconciliationDraft>();
    public DbSet<PreliminaryRevision> PreliminaryRevisions=>Set<PreliminaryRevision>();
    public DbSet<PreliminaryItem> PreliminaryItems=>Set<PreliminaryItem>();
    public DbSet<ManualFileReview> ManualFileReviews=>Set<ManualFileReview>();
    public DbSet<RelationPosition> RelationPositions=>Set<RelationPosition>();
    public DbSet<SettlementProcess> SettlementProcesses=>Set<SettlementProcess>();
    public DbSet<ClosingSnapshot> ClosingSnapshots=>Set<ClosingSnapshot>();
    public DbSet<OperatingBalanceChange> OperatingBalanceChanges=>Set<OperatingBalanceChange>();
    public DbSet<SettlementAuthorization> SettlementAuthorizations=>Set<SettlementAuthorization>();
    public DbSet<SettlementReversal> SettlementReversals=>Set<SettlementReversal>();
    public DbSet<ExportBatch> ExportBatches=>Set<ExportBatch>();
    public DbSet<ExportArtifact> ExportArtifacts=>Set<ExportArtifact>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.HasDefaultSchema("cartera");
        ImportModelMapping.Configure(b, this);
        ReconciliationMapping.Configure(b,this);
        SettlementMapping.Configure(b,this);
        b.Entity<ApplicationUser>().HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ApplicationUser>().Property(x => x.DisplayName).HasMaxLength(160);
        b.Entity<ApplicationUser>().HasIndex(x => x.NormalizedEmail).IsUnique();
        b.Entity<Tenant>().Property(x => x.Name).HasMaxLength(160);
        b.Entity<TenantSettings>().HasKey(x => x.TenantId);
        b.Entity<TenantSettings>().HasOne<Tenant>().WithOne().HasForeignKey<TenantSettings>(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<TenantSettings>().Property(x => x.DisplayName).HasMaxLength(160);
        b.Entity<TenantSettings>().Property(x => x.TimeZone).HasMaxLength(100);
        b.Entity<TenantSettings>().HasQueryFilter(x => ScopeTenantId != null && x.TenantId == ScopeTenantId);
        b.Entity<SmtpConfiguration>().HasKey(x => x.TenantId);
        b.Entity<SmtpConfiguration>().HasOne<Tenant>().WithOne().HasForeignKey<SmtpConfiguration>(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<SmtpConfiguration>().Property(x => x.Host).HasMaxLength(255);
        b.Entity<SmtpConfiguration>().Property(x => x.FromAddress).HasMaxLength(320);
        b.Entity<SmtpConfiguration>().HasQueryFilter(x => ScopeTenantId != null && x.TenantId == ScopeTenantId);
        b.Entity<AuditEvent>().HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<AuditEvent>().Property(x => x.Action).HasMaxLength(120);
        b.Entity<AuditEvent>().Property(x => x.Detail).HasMaxLength(2000);
        b.Entity<AuditEvent>().HasIndex(x => new { x.TenantId, x.OccurredAtUtc });
        b.Entity<AuditEvent>().HasQueryFilter(x => ScopeTenantId != null && x.TenantId == ScopeTenantId);
        b.Entity<UserSession>().HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<UserSession>().HasIndex(x => new { x.UserId, x.ExpiresAtUtc });
    }
    private void GuardWrites()
    {
        ChangeTracker.DetectChanges();
        foreach (var e in ChangeTracker.Entries<ITenantOwned>().Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (ScopeTenantId is null || e.Entity.TenantId != ScopeTenantId ||
                (e.State != EntityState.Added && e.Property(x => x.TenantId).OriginalValue != ScopeTenantId))
                throw new UnauthorizedAccessException("La escritura no pertenece al tenant autorizado.");
            if (e.Entity is AuditEvent && e.State != EntityState.Added)
                throw new InvalidOperationException("Los eventos de auditoría no se pueden modificar.");
            if (e.Entity is TenantRecord && e.State == EntityState.Deleted)
                throw new InvalidOperationException("Los registros operativos se conservan para trazabilidad. Desactive la configuración.");
            if (e.Entity is NormalizedMovement or BalanceSnapshot && e.State != EntityState.Added)
                throw new InvalidOperationException("Los movimientos y snapshots son inmutables.");
            if(e.Entity is PreliminaryItem && e.State!=EntityState.Added || e.Entity is PreliminaryRevision && e.State==EntityState.Modified && (string?)e.Property("State").OriginalValue!="Building")
                throw new InvalidOperationException("Las revisiones preliminares completas son inmutables.");
            if(e.Entity is ClosingSnapshot or OperatingBalanceChange or SettlementReversal or ExportArtifact && e.State!=EntityState.Added)
                throw new InvalidOperationException("Los registros contables históricos son inmutables.");
            if (e.Entity is ConfigurationVersion && e.State == EntityState.Modified && (string?)e.Property("State").OriginalValue == "Published")
                throw new InvalidOperationException("Copie la versión publicada antes de modificarla.");
        }
        if (ChangeTracker.Entries<HostAuditEvent>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Los eventos de auditoría no se pueden modificar.");
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) { GuardWrites(); return base.SaveChanges(acceptAllChangesOnSuccess); }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    { GuardWrites(); return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken); }
}
