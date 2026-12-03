$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$env:ASPNETCORE_ENVIRONMENT = 'Development'
& dotnet run --project (Join-Path $taskRoot 'src/iMatch.Cartera.Web') --configuration Release --no-launch-profile --urls 'https://localhost:7246'
if ($LASTEXITCODE -ne 0) { throw 'No se pudo iniciar iMatch CARTERA.' }
