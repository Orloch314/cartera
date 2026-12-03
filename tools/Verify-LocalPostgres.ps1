$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$passwordLine = [IO.File]::ReadAllLines((Join-Path $taskRoot '.env')) | Where-Object { $_.StartsWith('CARTERA_POSTGRES_APP_PASSWORD=') }
if (!$passwordLine) { throw 'Falta credencial local de aplicación.' }
$password = $passwordLine.Substring('CARTERA_POSTGRES_APP_PASSWORD='.Length)
$query = @'
SELECT current_database(), current_user, current_setting('server_version');
SELECT has_schema_privilege(current_user,'cartera','USAGE') AS puede_usar_esquema,
       has_schema_privilege(current_user,'cartera','CREATE') AS puede_crear_tablas;
SELECT rolsuper,rolcreatedb,rolcreaterole FROM pg_roles WHERE rolname=current_user;
SELECT 'tablas', count(*) FROM information_schema.tables WHERE table_schema='cartera' AND table_type='BASE TABLE';
SELECT 'indices', count(*) FROM pg_indexes WHERE schemaname='cartera';
SELECT 'restricciones', contype, count(*) FROM pg_constraint c JOIN pg_namespace n ON n.oid=c.connamespace WHERE n.nspname='cartera' GROUP BY contype ORDER BY contype;
SELECT 'triggers_usuario', count(*) FROM pg_trigger t JOIN pg_class c ON c.oid=t.tgrelid JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='cartera' AND NOT t.tgisinternal;
SELECT 'tablas_migrador', bool_and(tableowner='imatch_cartera_migrator') FROM pg_tables WHERE schemaname='cartera';
SELECT 'migracion_cierre', count(*) FROM cartera."__EFMigrationsHistory" WHERE "MigrationId" LIKE '%SettlementSnapshotsAndExports';
SELECT 'revisiones_anteriores_con_fallback', count(*) FROM cartera."PreliminaryRevisions" WHERE "InputFilesJson" IN ('null'::jsonb,'{}'::jsonb);
'@
# Contraseña por stdin, sin argumentos ni registros. Solo instancia/base exclusivas.
($password + "`n" + $query) | & docker exec -i imatch-cartera-postgres sh -c 'IFS= read -r PGPASSWORD; export PGPASSWORD; exec psql -h 127.0.0.1 -U imatch_cartera_app -d imatch_cartera -v ON_ERROR_STOP=1 -At'
if ($LASTEXITCODE -ne 0) { throw 'Falló la validación del acceso de aplicación a PostgreSQL.' }
