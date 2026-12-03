param([switch]$CreateContainer)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$envFile = Join-Path $taskRoot '.env'
function New-Password { [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32)) }
if (!(Test-Path -LiteralPath $envFile)) {
    $values = @{
        CARTERA_POSTGRES_ADMIN_PASSWORD = New-Password
        CARTERA_POSTGRES_MIGRATION_PASSWORD = New-Password
        CARTERA_POSTGRES_APP_PASSWORD = New-Password
    }
    $lines = $values.GetEnumerator() | ForEach-Object { $_.Key + '=' + $_.Value }
    [IO.File]::WriteAllLines($envFile, [string[]]$lines)
} else {
    $values = @{}
    foreach ($line in [IO.File]::ReadAllLines($envFile)) {
        if ($line -match '^(CARTERA_POSTGRES_[A-Z_]+)=(\w+)$') { $values[$Matches[1]] = $Matches[2] }
    }
}
if ($values.Count -ne 3) { throw 'Archivo .env local incompleto. No se muestran ni reemplazan sus valores.' }
if ($CreateContainer) {
    & docker compose --project-name imatch-cartera --project-directory $taskRoot -f (Join-Path $taskRoot 'compose.yaml') up -d --no-recreate postgres
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo iniciar PostgreSQL exclusivo de CARTERA.' }
}
$ready = $false
for ($i=0; $i -lt 30; $i++) {
    & docker exec imatch-cartera-postgres pg_isready -U cartera_admin -d postgres *> $null
    if ($LASTEXITCODE -eq 0) { $ready = $true; break }
    Start-Sleep -Seconds 1
}
if (!$ready) { throw 'PostgreSQL CARTERA no está disponible.' }
# Los nombres son exclusivos de esta instancia. Nunca se accede a otro contenedor.
$sql = @'
SELECT 'CREATE ROLE imatch_cartera_migrator LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD ''{0}'''
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname='imatch_cartera_migrator') \gexec
SELECT 'CREATE ROLE imatch_cartera_app LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD ''{1}'''
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname='imatch_cartera_app') \gexec
SELECT 'CREATE DATABASE imatch_cartera OWNER imatch_cartera_migrator'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname='imatch_cartera') \gexec
REVOKE ALL ON DATABASE imatch_cartera FROM PUBLIC;
GRANT CONNECT ON DATABASE imatch_cartera TO imatch_cartera_app;
\connect imatch_cartera
REVOKE ALL ON SCHEMA public FROM PUBLIC;
CREATE SCHEMA IF NOT EXISTS cartera AUTHORIZATION imatch_cartera_migrator;
GRANT USAGE ON SCHEMA cartera TO imatch_cartera_app;
ALTER DEFAULT PRIVILEGES FOR ROLE imatch_cartera_migrator IN SCHEMA cartera GRANT SELECT,INSERT,UPDATE,DELETE ON TABLES TO imatch_cartera_app;
ALTER DEFAULT PRIVILEGES FOR ROLE imatch_cartera_migrator IN SCHEMA cartera GRANT USAGE,SELECT ON SEQUENCES TO imatch_cartera_app;
\connect postgres
SELECT 'CREATE DATABASE imatch_cartera_tests OWNER imatch_cartera_migrator'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname='imatch_cartera_tests') \gexec
REVOKE ALL ON DATABASE imatch_cartera_tests FROM PUBLIC;
GRANT CONNECT ON DATABASE imatch_cartera_tests TO imatch_cartera_app;
\connect imatch_cartera_tests
REVOKE ALL ON SCHEMA public FROM PUBLIC;
CREATE SCHEMA IF NOT EXISTS cartera AUTHORIZATION imatch_cartera_migrator;
GRANT USAGE ON SCHEMA cartera TO imatch_cartera_app;
ALTER DEFAULT PRIVILEGES FOR ROLE imatch_cartera_migrator IN SCHEMA cartera GRANT SELECT,INSERT,UPDATE,DELETE ON TABLES TO imatch_cartera_app;
ALTER DEFAULT PRIVILEGES FOR ROLE imatch_cartera_migrator IN SCHEMA cartera GRANT USAGE,SELECT ON SEQUENCES TO imatch_cartera_app;
'@ -f $values.CARTERA_POSTGRES_MIGRATION_PASSWORD, $values.CARTERA_POSTGRES_APP_PASSWORD
$sql | & docker exec -i imatch-cartera-postgres psql -U cartera_admin -d postgres -v ON_ERROR_STOP=1 -q
if ($LASTEXITCODE -ne 0) { throw 'Falló la creación de la base o de los permisos exclusivos.' }
$secrets = @{
    'ConnectionStrings:DefaultConnection' = 'Host=127.0.0.1;Port=5436;Database=imatch_cartera;Username=imatch_cartera_app;Password=' + $values.CARTERA_POSTGRES_APP_PASSWORD
    'ConnectionStrings:MigrationConnection' = 'Host=127.0.0.1;Port=5436;Database=imatch_cartera;Username=imatch_cartera_migrator;Password=' + $values.CARTERA_POSTGRES_MIGRATION_PASSWORD
}
$secrets | ConvertTo-Json | & dotnet user-secrets set --project (Join-Path $taskRoot 'src/iMatch.Cartera.Web') *> $null
if ($LASTEXITCODE -ne 0) { throw 'No se pudieron guardar las conexiones en User Secrets.' }
Write-Output 'Instancia CARTERA: PostgreSQL 18.4, 127.0.0.1:5436; base imatch_cartera; roles exclusivos y conexiones guardadas en User Secrets.'
