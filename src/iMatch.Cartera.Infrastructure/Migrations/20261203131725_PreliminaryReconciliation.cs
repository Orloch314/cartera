using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace iMatch.Cartera.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PreliminaryReconciliation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_Movements_TenantId_RelationId_Id",
                schema: "cartera",
                table: "Movements",
                columns: new[] { "TenantId", "RelationId", "Id" });

            migrationBuilder.CreateTable(
                name: "ManualFileReviews",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceRevision = table.Column<int>(type: "integer", nullable: false),
                    Stage = table.Column<string>(type: "text", nullable: false),
                    ActorId = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    OriginalName = table.Column<string>(type: "text", nullable: false),
                    Sha256 = table.Column<string>(type: "text", nullable: false),
                    RowsJson = table.Column<string>(type: "jsonb", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    AppliedRevisionId = table.Column<Guid>(type: "uuid", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManualFileReviews", x => x.Id);
                    table.UniqueConstraint("AK_ManualFileReviews_TenantId_RelationId_Id", x => new { x.TenantId, x.RelationId, x.Id });
                    table.ForeignKey(
                        name: "FK_ManualFileReviews_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PreliminaryItems",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    RevisionId = table.Column<Guid>(type: "uuid", nullable: false),
                    MovementId = table.Column<Guid>(type: "uuid", nullable: false),
                    State = table.Column<string>(type: "text", nullable: false),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    Rule = table.Column<string>(type: "text", nullable: false),
                    Classification = table.Column<string>(type: "text", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PreliminaryItems", x => x.Id);
                    table.UniqueConstraint("AK_PreliminaryItems_TenantId_RelationId_Id", x => new { x.TenantId, x.RelationId, x.Id });
                    table.CheckConstraint("CK_PreliminaryItemState", "\"State\" IN ('Automatic','Canceled','ManualPRE','ManualPOST','Pending')");
                    table.ForeignKey(
                        name: "FK_PreliminaryItems_Movements_TenantId_RelationId_MovementId",
                        columns: x => new { x.TenantId, x.RelationId, x.MovementId },
                        principalSchema: "cartera",
                        principalTable: "Movements",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PreliminaryItems_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PreliminaryRevisions",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConfigurationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    State = table.Column<string>(type: "text", nullable: false),
                    ActorId = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    FilesJson = table.Column<string>(type: "jsonb", nullable: false),
                    InstructionsJson = table.Column<string>(type: "jsonb", nullable: false),
                    SummaryJson = table.Column<string>(type: "jsonb", nullable: false),
                    ConflictsJson = table.Column<string>(type: "jsonb", nullable: false),
                    TimingsJson = table.Column<string>(type: "jsonb", nullable: false),
                    Fingerprint = table.Column<string>(type: "text", nullable: false),
                    EngineVersion = table.Column<string>(type: "text", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PreliminaryRevisions", x => x.Id);
                    table.UniqueConstraint("AK_PreliminaryRevisions_TenantId_RelationId_DraftId_Id", x => new { x.TenantId, x.RelationId, x.DraftId, x.Id });
                    table.UniqueConstraint("AK_PreliminaryRevisions_TenantId_RelationId_Id", x => new { x.TenantId, x.RelationId, x.Id });
                    table.CheckConstraint("CK_PreliminaryState", "\"State\" IN ('Building','Valid','Conflict')");
                    table.ForeignKey(
                        name: "FK_PreliminaryRevisions_ConfigurationVersions_TenantId_Relatio~",
                        columns: x => new { x.TenantId, x.RelationId, x.ConfigurationId },
                        principalSchema: "cartera",
                        principalTable: "ConfigurationVersions",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PreliminaryRevisions_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReconciliationDrafts",
                schema: "cartera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RelationId = table.Column<Guid>(type: "uuid", nullable: false),
                    PeriodId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    CurrentRevisionId = table.Column<Guid>(type: "uuid", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReconciliationDrafts", x => x.Id);
                    table.UniqueConstraint("AK_ReconciliationDrafts_TenantId_RelationId_Id", x => new { x.TenantId, x.RelationId, x.Id });
                    table.ForeignKey(
                        name: "FK_ReconciliationDrafts_Periods_TenantId_RelationId_PeriodId",
                        columns: x => new { x.TenantId, x.RelationId, x.PeriodId },
                        principalSchema: "cartera",
                        principalTable: "Periods",
                        principalColumns: new[] { "TenantId", "RelationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReconciliationDrafts_PreliminaryRevisions_TenantId_Relation~",
                        columns: x => new { x.TenantId, x.RelationId, x.Id, x.CurrentRevisionId },
                        principalSchema: "cartera",
                        principalTable: "PreliminaryRevisions",
                        principalColumns: new[] { "TenantId", "RelationId", "DraftId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReconciliationDrafts_Relations_TenantId_RelationId",
                        columns: x => new { x.TenantId, x.RelationId },
                        principalSchema: "cartera",
                        principalTable: "Relations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ManualFileReviews_TenantId_RelationId_DraftId_AppliedRevisi~",
                schema: "cartera",
                table: "ManualFileReviews",
                columns: new[] { "TenantId", "RelationId", "DraftId", "AppliedRevisionId" });

            migrationBuilder.CreateIndex(
                name: "IX_PreliminaryItems_RevisionId_MovementId",
                schema: "cartera",
                table: "PreliminaryItems",
                columns: new[] { "RevisionId", "MovementId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PreliminaryItems_RevisionId_State_GroupId",
                schema: "cartera",
                table: "PreliminaryItems",
                columns: new[] { "RevisionId", "State", "GroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_PreliminaryItems_TenantId_RelationId_MovementId",
                schema: "cartera",
                table: "PreliminaryItems",
                columns: new[] { "TenantId", "RelationId", "MovementId" });

            migrationBuilder.CreateIndex(
                name: "IX_PreliminaryItems_TenantId_RelationId_RevisionId",
                schema: "cartera",
                table: "PreliminaryItems",
                columns: new[] { "TenantId", "RelationId", "RevisionId" });

            migrationBuilder.CreateIndex(
                name: "IX_PreliminaryRevisions_DraftId_Number",
                schema: "cartera",
                table: "PreliminaryRevisions",
                columns: new[] { "DraftId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PreliminaryRevisions_TenantId_RelationId_ConfigurationId",
                schema: "cartera",
                table: "PreliminaryRevisions",
                columns: new[] { "TenantId", "RelationId", "ConfigurationId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationDrafts_TenantId_RelationId_Id_CurrentRevision~",
                schema: "cartera",
                table: "ReconciliationDrafts",
                columns: new[] { "TenantId", "RelationId", "Id", "CurrentRevisionId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationDrafts_TenantId_RelationId_PeriodId",
                schema: "cartera",
                table: "ReconciliationDrafts",
                columns: new[] { "TenantId", "RelationId", "PeriodId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ManualFileReviews_PreliminaryRevisions_TenantId_RelationId_~",
                schema: "cartera",
                table: "ManualFileReviews",
                columns: new[] { "TenantId", "RelationId", "DraftId", "AppliedRevisionId" },
                principalSchema: "cartera",
                principalTable: "PreliminaryRevisions",
                principalColumns: new[] { "TenantId", "RelationId", "DraftId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ManualFileReviews_ReconciliationDrafts_TenantId_RelationId_~",
                schema: "cartera",
                table: "ManualFileReviews",
                columns: new[] { "TenantId", "RelationId", "DraftId" },
                principalSchema: "cartera",
                principalTable: "ReconciliationDrafts",
                principalColumns: new[] { "TenantId", "RelationId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                CREATE FUNCTION cartera.guard_preliminary_history() RETURNS trigger LANGUAGE plpgsql AS $$
                DECLARE prior jsonb; upcoming jsonb;
                BEGIN
                    IF TG_OP='DELETE' THEN RAISE EXCEPTION 'La historia preliminar no se elimina' USING ERRCODE='23514'; END IF;
                    prior:=to_jsonb(OLD);upcoming:=to_jsonb(NEW);
                    IF prior->'TenantId' IS DISTINCT FROM upcoming->'TenantId' OR prior->'RelationId' IS DISTINCT FROM upcoming->'RelationId'
                       OR prior->'Id' IS DISTINCT FROM upcoming->'Id' OR prior->'DraftId' IS DISTINCT FROM upcoming->'DraftId' THEN
                        RAISE EXCEPTION 'Ámbito preliminar inmutable' USING ERRCODE='23514';
                    END IF;
                    IF TG_TABLE_NAME='PreliminaryItems' OR (TG_TABLE_NAME='PreliminaryRevisions' AND prior->>'State'<>'Building')
                       OR (TG_TABLE_NAME='ManualFileReviews' AND (prior->>'Status'<>'Review'
                          OR (prior-ARRAY['Status','AppliedRevisionId']) IS DISTINCT FROM (upcoming-ARRAY['Status','AppliedRevisionId']))) THEN
                        RAISE EXCEPTION 'La revisión completa es inmutable' USING ERRCODE='23514';
                    END IF;
                    IF TG_TABLE_NAME='ReconciliationDrafts' THEN
                        IF NEW."PeriodId"<>OLD."PeriodId" OR NEW."Revision"<>OLD."Revision"+1 OR NOT EXISTS
                          (SELECT 1 FROM cartera."PreliminaryRevisions" r WHERE r."Id"=NEW."CurrentRevisionId" AND r."DraftId"=NEW."Id"
                           AND r."Number"=NEW."Revision" AND r."State" IN ('Valid','Conflict')) THEN
                            RAISE EXCEPTION 'Cabecera preliminar incoherente' USING ERRCODE='23514';
                        END IF;
                    END IF;
                    RETURN NEW;
                END $$;
                CREATE FUNCTION cartera.guard_preliminary_insert() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM inserted_rows i JOIN cartera."PreliminaryRevisions" r ON r."Id"=i."RevisionId" WHERE r."State"<>'Building') THEN
                        RAISE EXCEPTION 'No se agregan miembros a una revisión completa' USING ERRCODE='23514';
                    END IF; RETURN NULL;
                END $$;
                DO $$ DECLARE item text; BEGIN
                    FOREACH item IN ARRAY ARRAY['ReconciliationDrafts','PreliminaryRevisions','PreliminaryItems','ManualFileReviews'] LOOP
                        EXECUTE format('CREATE TRIGGER guard_preliminary_history BEFORE UPDATE OR DELETE ON cartera.%I FOR EACH ROW EXECUTE FUNCTION cartera.guard_preliminary_history()',item);
                    END LOOP;
                END $$;
                CREATE TRIGGER guard_preliminary_insert AFTER INSERT ON cartera."PreliminaryItems"
                  REFERENCING NEW TABLE AS inserted_rows FOR EACH STATEMENT EXECUTE FUNCTION cartera.guard_preliminary_insert();
                """);

            migrationBuilder.AddForeignKey(
                name: "FK_PreliminaryItems_PreliminaryRevisions_TenantId_RelationId_R~",
                schema: "cartera",
                table: "PreliminaryItems",
                columns: new[] { "TenantId", "RelationId", "RevisionId" },
                principalSchema: "cartera",
                principalTable: "PreliminaryRevisions",
                principalColumns: new[] { "TenantId", "RelationId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PreliminaryRevisions_ReconciliationDrafts_TenantId_Relation~",
                schema: "cartera",
                table: "PreliminaryRevisions",
                columns: new[] { "TenantId", "RelationId", "DraftId" },
                principalSchema: "cartera",
                principalTable: "ReconciliationDrafts",
                principalColumns: new[] { "TenantId", "RelationId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ReconciliationDrafts_PreliminaryRevisions_TenantId_Relation~",
                schema: "cartera",
                table: "ReconciliationDrafts");

            migrationBuilder.DropTable(
                name: "ManualFileReviews",
                schema: "cartera");

            migrationBuilder.DropTable(
                name: "PreliminaryItems",
                schema: "cartera");

            migrationBuilder.DropTable(
                name: "PreliminaryRevisions",
                schema: "cartera");

            migrationBuilder.DropTable(
                name: "ReconciliationDrafts",
                schema: "cartera");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Movements_TenantId_RelationId_Id",
                schema: "cartera",
                table: "Movements");
            migrationBuilder.Sql("DROP FUNCTION cartera.guard_preliminary_history(); DROP FUNCTION cartera.guard_preliminary_insert();");
        }
    }
}
