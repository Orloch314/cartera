param([string]$Filter='')
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$values = @{}
foreach ($line in [IO.File]::ReadAllLines((Join-Path $taskRoot '.env'))) {
    if ($line -match '^(CARTERA_POSTGRES_[A-Z_]+)=(\w+)$') { $values[$Matches[1]]=$Matches[2] }
}
try {
    $env:CARTERA_TEST_CONNECTION = 'Host=127.0.0.1;Port=5436;Database=imatch_cartera_tests;Username=imatch_cartera_migrator;Password=' + $values.CARTERA_POSTGRES_MIGRATION_PASSWORD
    $env:CARTERA_TEST_APP_CONNECTION = 'Host=127.0.0.1;Port=5436;Database=imatch_cartera_tests;Username=imatch_cartera_app;Password=' + $values.CARTERA_POSTGRES_APP_PASSWORD
    $filterArgs=if($Filter){@('--filter',$Filter)}else{@()}
    & dotnet test (Join-Path $taskRoot 'iMatch.Cartera.sln') --configuration Release --no-restore --logger 'trx;LogFileName=package4.trx' @filterArgs
    if ($LASTEXITCODE -ne 0) { throw 'Fallaron las pruebas de CARTERA.' }
} finally {
    Remove-Item Env:CARTERA_TEST_CONNECTION -ErrorAction SilentlyContinue
    Remove-Item Env:CARTERA_TEST_APP_CONNECTION -ErrorAction SilentlyContinue
}
