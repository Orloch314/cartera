using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace iMatch.Cartera.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ConfigurationAndMovementImports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FinancialParties",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialParties", x => x.Id);
                    table.UniqueConstraint("AK_FinancialParties_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_FinancialParties_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "cartera",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Relations",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProcessorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Currency = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Relations", x => x.Id);
                    table.UniqueConstraint("AK_Relations_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_Relations_FinancialParties_TenantId_EntityId",
                        columns: x => new { x.TenantId, x.EntityId },
                        principalSchema: "cartera",
                        principalTable: "FinancialParties",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Relations_FinancialParties_TenantId_ProcessorId",
                        columns: x => new { x.TenantId, x.ProcessorId },
                        principalSchema: "cartera",
                        principalTable: "FinancialParties",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Relations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "cartera",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConfigurationVersions",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    State = table.Column<string>(type: "text", nullable: false),
                    ConfigurationJson = table.Column<string>(type: "jsonb", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PublishedBy = table.Column<string>(type: "text", nullable: true),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConfigurationVersions", x => x.Id);
                    table.UniqueConstraint("AK_ConfigurationVersions_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.UniqueConstraint("AK_ConfigurationVersions_TenantId_RelationId_Id", x => new { x.TenantId, x.RelationId, x.Id });
                    table.CheckConstraint("CK_VersionState", "\"State\" IN ('Draft','Published')");
                    table.ForeignKey(
                        name: "FK_ConfigurationVersions_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConfigurationVersions_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "cartera",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Periods",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReconciliationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Periods", x => x.Id);
                    table.UniqueConstraint("AK_Periods_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.UniqueConstraint("AK_Periods_TenantId_RelationId_Id", x => new { x.TenantId, x.RelationId, x.Id });
                    table.CheckConstraint("CK_PeriodDates", "\"StartDate\" <= \"EndDate\"");
                    table.ForeignKey(
                        name: "FK_Periods_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Periods_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "cartera",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BalanceSnapshot",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    PeriodId = table.Column<Guid>(type: "uuid", nullable: false),
                    VersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    OpeningBalance = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: true),
                    ClosingBalance = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: false),
                    MovementIdsJson = table.Column<string>(type: "jsonb", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BalanceSnapshot", x => x.Id);
                    table.UniqueConstraint("AK_BalanceSnapshot_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_BalanceSnapshot_ConfigurationVersions_TenantId_RelationId_V~",
                        columns: x => new { x.TenantId, x.RelationId, x.VersionId },
                        principalSchema: "cartera",
                        principalTable: "ConfigurationVersions",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BalanceSnapshot_Periods_TenantId_RelationId_PeriodId",
                        columns: x => new { x.TenantId, x.RelationId, x.PeriodId },
                        principalSchema: "cartera",
                        principalTable: "Periods",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BalanceSnapshot_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BalanceSnapshot_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "cartera",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ImportedFiles",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    VersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    PeriodId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    OriginalName = table.Column<string>(type: "text", nullable: false),
                    Sha256 = table.Column<string>(type: "text", nullable: false),
                    Bytes = table.Column<long>(type: "bigint", nullable: false),
                    ActorId = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    DeclaredCount = table.Column<int>(type: "integer", nullable: true),
                    RowCount = table.Column<int>(type: "integer", nullable: false),
                    OpeningBalance = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: true),
                    ClosingBalance = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: true),
                    Debits = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: false),
                    Credits = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: false),
                    ComputedClosing = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: true),
                    BalanceDifference = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: true),
                    ErrorsJson = table.Column<string>(type: "jsonb", nullable: false),
                    WarningsJson = table.Column<string>(type: "jsonb", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImportedFiles", x => x.Id);
                    table.UniqueConstraint("AK_ImportedFiles_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.UniqueConstraint("AK_ImportedFiles_TenantId_RelationId_Id", x => new { x.TenantId, x.RelationId, x.Id });
                    table.ForeignKey(
                        name: "FK_ImportedFiles_ConfigurationVersions_TenantId_RelationId_Ver~",
                        columns: x => new { x.TenantId, x.RelationId, x.VersionId },
                        principalSchema: "cartera",
                        principalTable: "ConfigurationVersions",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImportedFiles_Periods_TenantId_RelationId_PeriodId",
                        columns: x => new { x.TenantId, x.RelationId, x.PeriodId },
                        principalSchema: "cartera",
                        principalTable: "Periods",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImportedFiles_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImportedFiles_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "cartera",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BalanceAdjustment",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    FileId = table.Column<Guid>(type: "uuid", nullable: false),
                    InformedOpening = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: false),
                    ProposedOpening = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: false),
                    Reason = table.Column<string>(type: "text", nullable: false),
                    RequestedBy = table.Column<string>(type: "text", nullable: false),
                    AuthorizedBy = table.Column<string>(type: "text", nullable: true),
                    AuthorizedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BalanceAdjustment", x => x.Id);
                    table.UniqueConstraint("AK_BalanceAdjustment_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_BalanceAdjustment_ImportedFiles_TenantId_RelationId_FileId",
                        columns: x => new { x.TenantId, x.RelationId, x.FileId },
                        principalSchema: "cartera",
                        principalTable: "ImportedFiles",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BalanceAdjustment_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BalanceAdjustment_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "cartera",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Movements",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    FileId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceRow = table.Column<int>(type: "integer", nullable: false),
                    Side = table.Column<string>(type: "text", nullable: false),
                    Nature = table.Column<string>(type: "text", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    RawDescription = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    RawReference = table.Column<string>(type: "text", nullable: false),
                    Reference = table.Column<string>(type: "text", nullable: false),
                    RawAmount = table.Column<string>(type: "text", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(28,8)", precision: 28, scale: 8, nullable: false),
                    InitialPending = table.Column<bool>(type: "boolean", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Movements", x => x.Id);
                    table.UniqueConstraint("AK_Movements_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.CheckConstraint("CK_MovementNature", "\"Nature\" IN ('C','D') AND \"Side\" IN ('Entity','Processor')");
                    table.ForeignKey(
                        name: "FK_Movements_ImportedFiles_TenantId_RelationId_FileId",
                        columns: x => new { x.TenantId, x.RelationId, x.FileId },
                        principalSchema: "cartera",
                        principalTable: "ImportedFiles",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Movements_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Movements_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "cartera",
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BalanceAdjustment_TenantId_RelationId_FileId",
                schema: "cartera",
                table: "BalanceAdjustment",
                columns: new[] { "TenantId", "RelationId", "FileId" });

            migrationBuilder.CreateIndex(
                name: "IX_BalanceSnapshot_TenantId_RelationId_PeriodId",
                schema: "cartera",
                table: "BalanceSnapshot",
                columns: new[] { "TenantId", "RelationId", "PeriodId" });

            migrationBuilder.CreateIndex(
                name: "IX_BalanceSnapshot_TenantId_RelationId_VersionId",
                schema: "cartera",
                table: "BalanceSnapshot",
                columns: new[] { "TenantId", "RelationId", "VersionId" });

            migrationBuilder.CreateIndex(
                name: "IX_ConfigurationVersions_TenantId_RelationId_Number",
                schema: "cartera",
                table: "ConfigurationVersions",
                columns: new[] { "TenantId", "RelationId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinancialParties_TenantId_Kind_Name",
                schema: "cartera",
                table: "FinancialParties",
                columns: new[] { "TenantId", "Kind", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ImportedFiles_TenantId_RelationId_Kind",
                schema: "cartera",
                table: "ImportedFiles",
                columns: new[] { "TenantId", "RelationId", "Kind" },
                unique: true,
                filter: "\"Status\" = 'Imported' AND \"Kind\" IN ('InitialEntity','InitialProcessor')");

            migrationBuilder.CreateIndex(
                name: "IX_ImportedFiles_TenantId_RelationId_Kind_Sha256",
                schema: "cartera",
                table: "ImportedFiles",
                columns: new[] { "TenantId", "RelationId", "Kind", "Sha256" },
                unique: true,
                filter: "\"Status\" = 'Imported'");

            migrationBuilder.CreateIndex(
                name: "IX_ImportedFiles_TenantId_RelationId_PeriodId",
                schema: "cartera",
                table: "ImportedFiles",
                columns: new[] { "TenantId", "RelationId", "PeriodId" });

            migrationBuilder.CreateIndex(
                name: "IX_ImportedFiles_TenantId_RelationId_VersionId",
                schema: "cartera",
                table: "ImportedFiles",
                columns: new[] { "TenantId", "RelationId", "VersionId" });

            migrationBuilder.CreateIndex(
                name: "IX_Movements_FileId_SourceRow",
                schema: "cartera",
                table: "Movements",
                columns: new[] { "FileId", "SourceRow" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Movements_TenantId_RelationId_FileId",
                schema: "cartera",
                table: "Movements",
                columns: new[] { "TenantId", "RelationId", "FileId" });

            migrationBuilder.CreateIndex(
                name: "IX_Movements_TenantId_RelationId_StartDate",
                schema: "cartera",
                table: "Movements",
                columns: new[] { "TenantId", "RelationId", "StartDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Relations_TenantId_EntityId_ProcessorId_Currency",
                schema: "cartera",
                table: "Relations",
                columns: new[] { "TenantId", "EntityId", "ProcessorId", "Currency" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Relations_TenantId_ProcessorId",
                schema: "cartera",
                table: "Relations",
                columns: new[] { "TenantId", "ProcessorId" });

            // Defense in depth: retained history cannot be rewritten through raw SQL.
            migrationBuilder.Sql("""
                CREATE FUNCTION cartera.guard_operational_history() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE prior jsonb; upcoming jsonb;
                BEGIN
                    IF TG_OP = 'DELETE' THEN
                        RAISE EXCEPTION 'La información operativa no se elimina físicamente' USING ERRCODE='23514';
                    END IF;
                    prior := to_jsonb(OLD); upcoming := to_jsonb(NEW);
                    IF prior->'TenantId' IS DISTINCT FROM upcoming->'TenantId'
                       OR prior->'Id' IS DISTINCT FROM upcoming->'Id'
                       OR prior->'RelationId' IS DISTINCT FROM upcoming->'RelationId'
                       OR (TG_TABLE_NAME = 'ConfigurationVersions' AND prior->>'State' = 'Published') THEN
                        RAISE EXCEPTION 'Ámbito o versión publicada inmutable' USING ERRCODE='23514';
                    END IF;
                    IF TG_TABLE_NAME IN ('Movements','BalanceSnapshot','Periods')
                       OR (TG_TABLE_NAME = 'ImportedFiles' AND prior->>'Status' <> 'Receiving')
                       OR (TG_TABLE_NAME = 'FinancialParties' AND prior->'Kind' IS DISTINCT FROM upcoming->'Kind')
                       OR (TG_TABLE_NAME = 'Relations' AND (prior->'EntityId' IS DISTINCT FROM upcoming->'EntityId'
                           OR prior->'ProcessorId' IS DISTINCT FROM upcoming->'ProcessorId'
                           OR prior->'Currency' IS DISTINCT FROM upcoming->'Currency')) THEN
                        RAISE EXCEPTION 'Historia operativa inmutable' USING ERRCODE='23514';
                    END IF;
                    RETURN NEW;
                END $$;
                DO $$ DECLARE item text; BEGIN
                    FOREACH item IN ARRAY ARRAY['FinancialParties','Relations','ConfigurationVersions','Periods','ImportedFiles','Movements','BalanceAdjustment','BalanceSnapshot'] LOOP
                        EXECUTE format('CREATE TRIGGER guard_history BEFORE UPDATE OR DELETE ON cartera.%I FOR EACH ROW EXECUTE FUNCTION cartera.guard_operational_history()', item);
                    END LOOP;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BalanceAdjustment",
                schema: "cartera");

            migrationBuilder.DropTable(
                name: "BalanceSnapshot",
                schema: "cartera");

            migrationBuilder.DropTable(
                name: "Movements",
                schema: "cartera");

            migrationBuilder.DropTable(
                name: "ImportedFiles",
                schema: "cartera");

            migrationBuilder.DropTable(
                name: "ConfigurationVersions",
                schema: "cartera");

            migrationBuilder.DropTable(
                name: "Periods",
                schema: "cartera");

            migrationBuilder.DropTable(
                name: "Relations",
                schema: "cartera");

            migrationBuilder.DropTable(
                name: "FinancialParties",
                schema: "cartera");
            migrationBuilder.Sql("DROP FUNCTION cartera.guard_operational_history();");
        }
    }
}
