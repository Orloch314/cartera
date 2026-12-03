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
'@
# Contraseña por stdin, sin argumentos ni registros. Solo instancia/base exclusivas.
($password + "`n" + $query) | & docker exec -i imatch-cartera-postgres sh -c 'IFS= read -r PGPASSWORD; export PGPASSWORD; exec psql -h 127.0.0.1 -U imatch_cartera_app -d imatch_cartera -v ON_ERROR_STOP=1 -At'
if ($LASTEXITCODE -ne 0) { throw 'Falló la validación del acceso de aplicación a PostgreSQL.' }
