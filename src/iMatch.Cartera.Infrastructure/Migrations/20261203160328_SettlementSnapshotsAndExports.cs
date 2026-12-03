using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace iMatch.Cartera.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SettlementSnapshotsAndExports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "InputFilesJson",
                schema: "cartera",
                table: "PreliminaryRevisions",
                type: "jsonb",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<long>(
                name: "PositionGeneration",
                schema: "cartera",
                table: "PreliminaryRevisions",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<Guid>(
                name: "PreviousSnapshotId",
                schema: "cartera",
                table: "PreliminaryRevisions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Previous",
                schema: "cartera",
                table: "PreliminaryItems",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ClosingSnapshots",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    RevisionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConfigurationId = table.Column<Guid>(type: "uuid", nullable: false),
                    PreviousSnapshotId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReprocessesSnapshotId = table.Column<Guid>(type: "uuid", nullable: true),
                    AuthorizationId = table.Column<Guid>(type: "uuid", nullable: true),
                    PositionGeneration = table.Column<long>(type: "bigint", nullable: false),
                    RelationName = table.Column<string>(type: "text", nullable: false),
                    EntityName = table.Column<string>(type: "text", nullable: false),
                    ProcessorName = table.Column<string>(type: "text", nullable: false),
                    Currency = table.Column<string>(type: "text", nullable: false),
                    ReconciliationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    OperatorId = table.Column<string>(type: "text", nullable: false),
                    ActorId = table.Column<string>(type: "text", nullable: false),
                    ConfirmedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Fingerprint = table.Column<string>(type: "text", nullable: false),
                    BalancesJson = table.Column<string>(type: "jsonb", nullable: false),
                    ChangesJson = table.Column<string>(type: "jsonb", nullable: false),
                    ProfilesJson = table.Column<string>(type: "jsonb", nullable: false),
                    NamesJson = table.Column<string>(type: "jsonb", nullable: false),
                    Treatment = table.Column<string>(type: "text", nullable: false),
                    OriginalExports = table.Column<bool>(type: "boolean", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClosingSnapshots", x => x.Id);
                    table.UniqueConstraint("AK_ClosingSnapshots_TenantId_RelationId_Id", x => new { x.TenantId, x.RelationId, x.Id });
                    table.ForeignKey(
                        name: "FK_ClosingSnapshots_ClosingSnapshots_TenantId_RelationId_Previ~",
                        columns: x => new { x.TenantId, x.RelationId, x.PreviousSnapshotId },
                        principalSchema: "cartera",
                        principalTable: "ClosingSnapshots",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClosingSnapshots_ConfigurationVersions_TenantId_RelationId_~",
                        columns: x => new { x.TenantId, x.RelationId, x.ConfigurationId },
                        principalSchema: "cartera",
                        principalTable: "ConfigurationVersions",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClosingSnapshots_PreliminaryRevisions_TenantId_RelationId_D~",
                        columns: x => new { x.TenantId, x.RelationId, x.DraftId, x.RevisionId },
                        principalSchema: "cartera",
                        principalTable: "PreliminaryRevisions",
                        principalColumns: new[] { "TenantId", "RelationId", "DraftId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClosingSnapshots_ReconciliationDrafts_TenantId_RelationId_D~",
                        columns: x => new { x.TenantId, x.RelationId, x.DraftId },
                        principalSchema: "cartera",
                        principalTable: "ReconciliationDrafts",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClosingSnapshots_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OperatingBalanceChanges",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    RevisionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Sequence = table.Column<int>(type: "integer", nullable: false),
                    Side = table.Column<string>(type: "text", nullable: false),
                    Field = table.Column<string>(type: "text", nullable: false),
                    Before = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: true),
                    After = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: false),
                    Difference = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: true),
                    Reason = table.Column<string>(type: "text", nullable: false),
                    ActorId = table.Column<string>(type: "text", nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperatingBalanceChanges", x => x.Id);
                    table.UniqueConstraint("AK_OperatingBalanceChanges_TenantId_RelationId_Id", x => new { x.TenantId, x.RelationId, x.Id });
                    table.ForeignKey(
                        name: "FK_OperatingBalanceChanges_PreliminaryRevisions_TenantId_Relat~",
                        columns: x => new { x.TenantId, x.RelationId, x.DraftId, x.RevisionId },
                        principalSchema: "cartera",
                        principalTable: "PreliminaryRevisions",
                        principalColumns: new[] { "TenantId", "RelationId", "DraftId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OperatingBalanceChanges_ReconciliationDrafts_TenantId_Relat~",
                        columns: x => new { x.TenantId, x.RelationId, x.DraftId },
                        principalSchema: "cartera",
                        principalTable: "ReconciliationDrafts",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OperatingBalanceChanges_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SettlementAuthorizations",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    RevisionId = table.Column<Guid>(type: "uuid", nullable: false),
                    SnapshotId = table.Column<Guid>(type: "uuid", nullable: true),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    ControlRevision = table.Column<int>(type: "integer", nullable: false),
                    PositionGeneration = table.Column<long>(type: "bigint", nullable: false),
                    Fingerprint = table.Column<string>(type: "text", nullable: false),
                    RequesterId = table.Column<string>(type: "text", nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    State = table.Column<string>(type: "text", nullable: false),
                    RequestReason = table.Column<string>(type: "text", nullable: false),
                    DecidedBy = table.Column<string>(type: "text", nullable: true),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecisionReason = table.Column<string>(type: "text", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SettlementAuthorizations", x => x.Id);
                    table.UniqueConstraint("AK_SettlementAuthorizations_TenantId_RelationId_Id", x => new { x.TenantId, x.RelationId, x.Id });
                    table.ForeignKey(
                        name: "FK_SettlementAuthorizations_PreliminaryRevisions_TenantId_Rela~",
                        columns: x => new { x.TenantId, x.RelationId, x.DraftId, x.RevisionId },
                        principalSchema: "cartera",
                        principalTable: "PreliminaryRevisions",
                        principalColumns: new[] { "TenantId", "RelationId", "DraftId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SettlementAuthorizations_ReconciliationDrafts_TenantId_Rela~",
                        columns: x => new { x.TenantId, x.RelationId, x.DraftId },
                        principalSchema: "cartera",
                        principalTable: "ReconciliationDrafts",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SettlementAuthorizations_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SettlementProcesses",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    RevisionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ControlRevision = table.Column<int>(type: "integer", nullable: false),
                    State = table.Column<string>(type: "text", nullable: false),
                    DifferenceTreatment = table.Column<string>(type: "text", nullable: false),
                    OriginalExports = table.Column<bool>(type: "boolean", nullable: false),
                    SnapshotId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReprocessesSnapshotId = table.Column<Guid>(type: "uuid", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SettlementProcesses", x => x.Id);
                    table.UniqueConstraint("AK_SettlementProcesses_TenantId_RelationId_Id", x => new { x.TenantId, x.RelationId, x.Id });
                    table.ForeignKey(
                        name: "FK_SettlementProcesses_PreliminaryRevisions_TenantId_RelationI~",
                        columns: x => new { x.TenantId, x.RelationId, x.DraftId, x.RevisionId },
                        principalSchema: "cartera",
                        principalTable: "PreliminaryRevisions",
                        principalColumns: new[] { "TenantId", "RelationId", "DraftId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SettlementProcesses_ReconciliationDrafts_TenantId_RelationI~",
                        columns: x => new { x.TenantId, x.RelationId, x.DraftId },
                        principalSchema: "cartera",
                        principalTable: "ReconciliationDrafts",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SettlementProcesses_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExportBatches",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SnapshotId = table.Column<Guid>(type: "uuid", nullable: false),
                    AlternativeConfigurationId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProfileKey = table.Column<string>(type: "text", nullable: false),
                    State = table.Column<string>(type: "text", nullable: false),
                    ActorId = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    FinishedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Error = table.Column<string>(type: "text", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExportBatches", x => x.Id);
                    table.UniqueConstraint("AK_ExportBatches_TenantId_RelationId_Id", x => new { x.TenantId, x.RelationId, x.Id });
                    table.ForeignKey(
                        name: "FK_ExportBatches_ClosingSnapshots_TenantId_RelationId_Snapshot~",
                        columns: x => new { x.TenantId, x.RelationId, x.SnapshotId },
                        principalSchema: "cartera",
                        principalTable: "ClosingSnapshots",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExportBatches_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RelationPositions",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SnapshotId = table.Column<Guid>(type: "uuid", nullable: true),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    InitialFilesJson = table.Column<string>(type: "jsonb", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RelationPositions", x => x.Id);
                    table.UniqueConstraint("AK_RelationPositions_TenantId_RelationId_Id", x => new { x.TenantId, x.RelationId, x.Id });
                    table.ForeignKey(
                        name: "FK_RelationPositions_ClosingSnapshots_TenantId_RelationId_Snap~",
                        columns: x => new { x.TenantId, x.RelationId, x.SnapshotId },
                        principalSchema: "cartera",
                        principalTable: "ClosingSnapshots",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RelationPositions_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SettlementReversals",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SnapshotId = table.Column<Guid>(type: "uuid", nullable: false),
                    AuthorizationId = table.Column<Guid>(type: "uuid", nullable: true),
                    PositionGeneration = table.Column<long>(type: "bigint", nullable: false),
                    ActorId = table.Column<string>(type: "text", nullable: false),
                    Reason = table.Column<string>(type: "text", nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SettlementReversals", x => x.Id);
                    table.UniqueConstraint("AK_SettlementReversals_TenantId_RelationId_Id", x => new { x.TenantId, x.RelationId, x.Id });
                    table.ForeignKey(
                        name: "FK_SettlementReversals_ClosingSnapshots_TenantId_RelationId_Sn~",
                        columns: x => new { x.TenantId, x.RelationId, x.SnapshotId },
                        principalSchema: "cartera",
                        principalTable: "ClosingSnapshots",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SettlementReversals_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExportArtifacts",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SnapshotId = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    DataSet = table.Column<string>(type: "text", nullable: false),
                    ProfileName = table.Column<string>(type: "text", nullable: false),
                    ConfigurationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Bytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "text", nullable: false),
                    GeneratedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ActorId = table.Column<string>(type: "text", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExportArtifacts", x => x.Id);
                    table.UniqueConstraint("AK_ExportArtifacts_TenantId_RelationId_Id", x => new { x.TenantId, x.RelationId, x.Id });
                    table.ForeignKey(
                        name: "FK_ExportArtifacts_ClosingSnapshots_TenantId_RelationId_Snapsh~",
                        columns: x => new { x.TenantId, x.RelationId, x.SnapshotId },
                        principalSchema: "cartera",
                        principalTable: "ClosingSnapshots",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExportArtifacts_ExportBatches_TenantId_RelationId_BatchId",
                        columns: x => new { x.TenantId, x.RelationId, x.BatchId },
                        principalSchema: "cartera",
                        principalTable: "ExportBatches",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExportArtifacts_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PreliminaryRevisions_TenantId_RelationId_PreviousSnapshotId",
                schema: "cartera",
                table: "PreliminaryRevisions",
                columns: new[] { "TenantId", "RelationId", "PreviousSnapshotId" });

            migrationBuilder.CreateIndex(
                name: "IX_ClosingSnapshots_TenantId_RelationId",
                schema: "cartera",
                table: "ClosingSnapshots",
                columns: new[] { "TenantId", "RelationId" });

            migrationBuilder.CreateIndex(
                name: "IX_ClosingSnapshots_TenantId_RelationId_ConfigurationId",
                schema: "cartera",
                table: "ClosingSnapshots",
                columns: new[] { "TenantId", "RelationId", "ConfigurationId" });

            migrationBuilder.CreateIndex(
                name: "IX_ClosingSnapshots_TenantId_RelationId_DraftId_RevisionId",
                schema: "cartera",
                table: "ClosingSnapshots",
                columns: new[] { "TenantId", "RelationId", "DraftId", "RevisionId" });

            migrationBuilder.CreateIndex(
                name: "IX_ClosingSnapshots_TenantId_RelationId_PreviousSnapshotId",
                schema: "cartera",
                table: "ClosingSnapshots",
                columns: new[] { "TenantId", "RelationId", "PreviousSnapshotId" });

            migrationBuilder.CreateIndex(
                name: "IX_ClosingSnapshots_TenantId_RelationId_RevisionId",
                schema: "cartera",
                table: "ClosingSnapshots",
                columns: new[] { "TenantId", "RelationId", "RevisionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClosingSnapshots_TenantId_RelationId_StartDate_EndDate",
                schema: "cartera",
                table: "ClosingSnapshots",
                columns: new[] { "TenantId", "RelationId", "StartDate", "EndDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ExportArtifacts_SnapshotId_BatchId_Name",
                schema: "cartera",
                table: "ExportArtifacts",
                columns: new[] { "SnapshotId", "BatchId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExportArtifacts_TenantId_RelationId_BatchId",
                schema: "cartera",
                table: "ExportArtifacts",
                columns: new[] { "TenantId", "RelationId", "BatchId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExportArtifacts_TenantId_RelationId_SnapshotId",
                schema: "cartera",
                table: "ExportArtifacts",
                columns: new[] { "TenantId", "RelationId", "SnapshotId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExportBatches_SnapshotId_ProfileKey",
                schema: "cartera",
                table: "ExportBatches",
                columns: new[] { "SnapshotId", "ProfileKey" },
                unique: true,
                filter: "\"State\" = 'Generating'");

            migrationBuilder.CreateIndex(
                name: "IX_ExportBatches_TenantId_RelationId",
                schema: "cartera",
                table: "ExportBatches",
                columns: new[] { "TenantId", "RelationId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExportBatches_TenantId_RelationId_SnapshotId",
                schema: "cartera",
                table: "ExportBatches",
                columns: new[] { "TenantId", "RelationId", "SnapshotId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperatingBalanceChanges_TenantId_RelationId",
                schema: "cartera",
                table: "OperatingBalanceChanges",
                columns: new[] { "TenantId", "RelationId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperatingBalanceChanges_TenantId_RelationId_DraftId_Revisio~",
                schema: "cartera",
                table: "OperatingBalanceChanges",
                columns: new[] { "TenantId", "RelationId", "DraftId", "RevisionId" });

            migrationBuilder.CreateIndex(
                name: "IX_RelationPositions_TenantId_RelationId",
                schema: "cartera",
                table: "RelationPositions",
                columns: new[] { "TenantId", "RelationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RelationPositions_TenantId_RelationId_SnapshotId",
                schema: "cartera",
                table: "RelationPositions",
                columns: new[] { "TenantId", "RelationId", "SnapshotId" });

            migrationBuilder.CreateIndex(
                name: "IX_SettlementAuthorizations_TenantId_RelationId",
                schema: "cartera",
                table: "SettlementAuthorizations",
                columns: new[] { "TenantId", "RelationId" });

            migrationBuilder.CreateIndex(
                name: "IX_SettlementAuthorizations_TenantId_RelationId_DraftId_Kind",
                schema: "cartera",
                table: "SettlementAuthorizations",
                columns: new[] { "TenantId", "RelationId", "DraftId", "Kind" },
                unique: true,
                filter: "\"State\" = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "IX_SettlementAuthorizations_TenantId_RelationId_DraftId_Revisi~",
                schema: "cartera",
                table: "SettlementAuthorizations",
                columns: new[] { "TenantId", "RelationId", "DraftId", "RevisionId" });

            migrationBuilder.CreateIndex(
                name: "IX_SettlementProcesses_TenantId_RelationId_DraftId",
                schema: "cartera",
                table: "SettlementProcesses",
                columns: new[] { "TenantId", "RelationId", "DraftId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SettlementProcesses_TenantId_RelationId_DraftId_RevisionId",
                schema: "cartera",
                table: "SettlementProcesses",
                columns: new[] { "TenantId", "RelationId", "DraftId", "RevisionId" });

            migrationBuilder.CreateIndex(
                name: "IX_SettlementReversals_TenantId_RelationId",
                schema: "cartera",
                table: "SettlementReversals",
                columns: new[] { "TenantId", "RelationId" });

            migrationBuilder.CreateIndex(
                name: "IX_SettlementReversals_TenantId_RelationId_SnapshotId",
                schema: "cartera",
                table: "SettlementReversals",
                columns: new[] { "TenantId", "RelationId", "SnapshotId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_PreliminaryRevisions_ClosingSnapshots_TenantId_RelationId_P~",
                schema: "cartera",
                table: "PreliminaryRevisions",
                columns: new[] { "TenantId", "RelationId", "PreviousSnapshotId" },
                principalSchema: "cartera",
                principalTable: "ClosingSnapshots",
                principalColumns: new[] { "TenantId", "RelationId", "Id" },
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.Sql(SettlementIntegritySql.Up);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SettlementIntegritySql.Down);
            migrationBuilder.DropForeignKey(
                name: "FK_PreliminaryRevisions_ClosingSnapshots_TenantId_RelationId_P~",
                schema: "cartera",
                table: "PreliminaryRevisions");

            migrationBuilder.DropTable(
                name: "ExportArtifacts",
                schema: "cartera");

            migrationBuilder.DropTable(
                name: "OperatingBalanceChanges",
                schema: "cartera");

            migrationBuilder.DropTable(
                name: "RelationPositions",
                schema: "cartera");

            migrationBuilder.DropTable(
                name: "SettlementAuthorizations",
                schema: "cartera");

            migrationBuilder.DropTable(
                name: "SettlementProcesses",
                schema: "cartera");

            migrationBuilder.DropTable(
                name: "SettlementReversals",
                schema: "cartera");

            migrationBuilder.DropTable(
                name: "ExportBatches",
                schema: "cartera");

            migrationBuilder.DropTable(
                name: "ClosingSnapshots",
                schema: "cartera");

            migrationBuilder.DropIndex(
                name: "IX_PreliminaryRevisions_TenantId_RelationId_PreviousSnapshotId",
                schema: "cartera",
                table: "PreliminaryRevisions");

            migrationBuilder.DropColumn(
                name: "InputFilesJson",
                schema: "cartera",
                table: "PreliminaryRevisions");

            migrationBuilder.DropColumn(
                name: "PositionGeneration",
                schema: "cartera",
                table: "PreliminaryRevisions");

            migrationBuilder.DropColumn(
                name: "PreviousSnapshotId",
                schema: "cartera",
                table: "PreliminaryRevisions");

            migrationBuilder.DropColumn(
                name: "Previous",
                schema: "cartera",
                table: "PreliminaryItems");
        }
    }
}
