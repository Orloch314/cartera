param([Parameter(Mandatory=$true)][string]$Email)
$ErrorActionPreference = 'Stop'
$taskRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$securePassword = Read-Host 'Contraseña inicial (mínimo 12 caracteres, mayúscula, minúscula, número y símbolo)' -AsSecureString
$previousEnvironment = $env:ASPNETCORE_ENVIRONMENT
try {
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:Bootstrap__Email = $Email
    $env:Bootstrap__Password = [Net.NetworkCredential]::new('', $securePassword).Password
    & dotnet run --project (Join-Path $taskRoot 'src/iMatch.Cartera.Web') --configuration Release --no-launch-profile --no-build -- --bootstrap
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo crear el administrador inicial.' }
} finally {
    Remove-Item Env:Bootstrap__Email -ErrorAction SilentlyContinue
    Remove-Item Env:Bootstrap__Password -ErrorAction SilentlyContinue
    $env:ASPNETCORE_ENVIRONMENT = $previousEnvironment
    $securePassword.Dispose()
}
