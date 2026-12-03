namespace iMatch.Cartera.Infrastructure.Migrations;

// Kept with the migration: these rules must remain reproducible independently of services.
internal static class SettlementIntegritySql
{
    internal const string Up = """
CREATE FUNCTION cartera.guard_financial_history() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
  IF TG_OP = 'DELETE' THEN RAISE EXCEPTION 'Financial history cannot be deleted' USING ERRCODE='23514'; END IF;
  IF TG_TABLE_NAME IN ('ClosingSnapshots','OperatingBalanceChanges','SettlementReversals','ExportArtifacts','AuditEvents','HostAuditEvents') THEN
    RAISE EXCEPTION 'Financial evidence is immutable' USING ERRCODE='23514';
  END IF;
  IF NEW."Id" <> OLD."Id" OR NEW."TenantId" <> OLD."TenantId" OR NEW."RelationId" <> OLD."RelationId" THEN
    RAISE EXCEPTION 'Financial scope is immutable' USING ERRCODE='23514';
  END IF;
  IF TG_TABLE_NAME = 'RelationPositions' THEN
    IF NEW."Generation" <> OLD."Generation"+1 OR NEW."InitialFilesJson" <> OLD."InitialFilesJson" THEN
      RAISE EXCEPTION 'Invalid position generation' USING ERRCODE='23514';
    END IF;
    IF NOT EXISTS (SELECT 1 FROM cartera."ClosingSnapshots" s WHERE s."Id"=NEW."SnapshotId" AND s."TenantId"=NEW."TenantId" AND s."RelationId"=NEW."RelationId" AND s."PreviousSnapshotId" IS NOT DISTINCT FROM OLD."SnapshotId" AND s."PositionGeneration"=NEW."Generation")
      AND NOT EXISTS (SELECT 1 FROM cartera."SettlementReversals" r JOIN cartera."ClosingSnapshots" s ON s."Id"=r."SnapshotId" WHERE r."SnapshotId"=OLD."SnapshotId" AND r."TenantId"=NEW."TenantId" AND r."RelationId"=NEW."RelationId" AND r."PositionGeneration"=NEW."Generation" AND s."PreviousSnapshotId" IS NOT DISTINCT FROM NEW."SnapshotId") THEN
      RAISE EXCEPTION 'Position requires a matching snapshot or reversal' USING ERRCODE='23514';
    END IF;
  ELSIF TG_TABLE_NAME = 'SettlementProcesses' THEN
    IF NEW."DraftId" <> OLD."DraftId" THEN RAISE EXCEPTION 'Draft is immutable' USING ERRCODE='23514'; END IF;
    IF OLD."State"='Confirmed' AND (NEW."State"<>'Annulled' OR (to_jsonb(NEW)-'State')<>(to_jsonb(OLD)-'State') OR NOT EXISTS (SELECT 1 FROM cartera."SettlementReversals" r WHERE r."SnapshotId"=OLD."SnapshotId")) THEN
      RAISE EXCEPTION 'Confirmed process is immutable' USING ERRCODE='23514';
    END IF;
    IF OLD."State"='Annulled' AND (NEW."State"<>'Prepared' OR NEW."ReprocessesSnapshotId" IS DISTINCT FROM OLD."SnapshotId" OR (to_jsonb(NEW)-ARRAY['State','ReprocessesSnapshotId'])<>(to_jsonb(OLD)-ARRAY['State','ReprocessesSnapshotId'])) THEN
      RAISE EXCEPTION 'Annulled process requires explicit reprocessing' USING ERRCODE='23514';
    END IF;
    IF NEW."State" NOT IN ('Draft','Prepared','Preliminary','AwaitingAuthorization','Confirmed','Annulled','Failed') THEN RAISE EXCEPTION 'Invalid process state' USING ERRCODE='23514'; END IF;
  ELSIF TG_TABLE_NAME = 'SettlementAuthorizations' THEN
    IF OLD."State"<>'Pending' OR NEW."State" NOT IN ('Approved','Rejected','Invalidated') OR NEW."DecidedBy" IS NULL OR NEW."DecidedAtUtc" IS NULL OR (to_jsonb(NEW)-ARRAY['State','DecidedBy','DecidedAtUtc','DecisionReason'])<>(to_jsonb(OLD)-ARRAY['State','DecidedBy','DecidedAtUtc','DecisionReason']) THEN
      RAISE EXCEPTION 'Authorization decision or evidence is immutable' USING ERRCODE='23514';
    END IF;
    IF NEW."State" IN ('Approved','Rejected') AND NEW."RequesterId"=NEW."DecidedBy" THEN RAISE EXCEPTION 'Self authorization prohibited' USING ERRCODE='23514'; END IF;
  ELSIF TG_TABLE_NAME = 'ExportBatches' THEN
    IF NOT ((OLD."State"='Pending' AND NEW."State"='Generating') OR (OLD."State"='Generating' AND NEW."State" IN ('Ready','Failed'))) OR (to_jsonb(NEW)-ARRAY['State','ActorId','CreatedAtUtc','FinishedAtUtc','Error'])<>(to_jsonb(OLD)-ARRAY['State','ActorId','CreatedAtUtc','FinishedAtUtc','Error']) THEN
      RAISE EXCEPTION 'Invalid export transition' USING ERRCODE='23514';
    END IF;
  END IF;
  RETURN NEW;
END $$;
DO $$ DECLARE tab text; BEGIN
  FOREACH tab IN ARRAY ARRAY['ClosingSnapshots','OperatingBalanceChanges','SettlementReversals','ExportArtifacts','AuditEvents','HostAuditEvents','RelationPositions','SettlementProcesses','SettlementAuthorizations','ExportBatches'] LOOP
    EXECUTE format('CREATE TRIGGER financial_history BEFORE UPDATE OR DELETE ON cartera.%I FOR EACH ROW EXECUTE FUNCTION cartera.guard_financial_history()',tab);
  END LOOP;
END $$;
CREATE FUNCTION cartera.guard_closed_preliminary() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE draft uuid;
BEGIN
  IF TG_TABLE_NAME='ReconciliationDrafts' THEN draft=NEW."Id"; ELSE draft=NEW."DraftId"; END IF;
  IF EXISTS (SELECT 1 FROM cartera."SettlementProcesses" p WHERE p."DraftId"=draft AND p."TenantId"=NEW."TenantId" AND p."State" IN ('Confirmed','Annulled')) THEN RAISE EXCEPTION 'Closed preliminary is immutable' USING ERRCODE='23514'; END IF;
  RETURN NEW;
END $$;
CREATE TRIGGER closed_preliminary BEFORE UPDATE ON cartera."ReconciliationDrafts" FOR EACH ROW EXECUTE FUNCTION cartera.guard_closed_preliminary();
CREATE TRIGGER closed_preliminary BEFORE INSERT ON cartera."PreliminaryRevisions" FOR EACH ROW EXECUTE FUNCTION cartera.guard_closed_preliminary();
""";
    internal const string Down = """
DROP TRIGGER closed_preliminary ON cartera."PreliminaryRevisions";
DROP TRIGGER closed_preliminary ON cartera."ReconciliationDrafts";
DROP FUNCTION cartera.guard_closed_preliminary();
DO $$ DECLARE tab text; BEGIN
  FOREACH tab IN ARRAY ARRAY['ClosingSnapshots','OperatingBalanceChanges','SettlementReversals','ExportArtifacts','AuditEvents','HostAuditEvents','RelationPositions','SettlementProcesses','SettlementAuthorizations','ExportBatches'] LOOP
    EXECUTE format('DROP TRIGGER financial_history ON cartera.%I',tab);
  END LOOP;
END $$;
DROP FUNCTION cartera.guard_financial_history();
""";
}
