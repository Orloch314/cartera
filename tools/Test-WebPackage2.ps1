param([string]$NodePath='node',[string]$PlaywrightPath='playwright')
$ErrorActionPreference='Stop'
$taskRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$secretFile=Join-Path $env:APPDATA 'Microsoft\UserSecrets\imatch-cartera-development-v1\secrets.json'
$review=Get-Content -LiteralPath $secretFile -Raw | ConvertFrom-Json -AsHashtable
try {
    $env:CARTERA_PLAYWRIGHT_PATH=$PlaywrightPath
    $env:CARTERA_REVIEW_HOST_EMAIL=$review['Bootstrap:Email']
    $env:CARTERA_REVIEW_HOST_PASSWORD=$review['Bootstrap:Password']
    $env:CARTERA_REVIEW_TENANT_PASSWORD=$review['Review:TenantPassword']
    $env:CARTERA_REVIEW_OPERATOR_PASSWORD=$review['Review:OperatorPassword']
    Push-Location $taskRoot
    try {
        & $NodePath tests/web/package2.cjs
        if($LASTEXITCODE -ne 0){throw 'Falló la aceptación web de Paquete 2.'}
        $result=Get-Content (Join-Path $taskRoot 'tmp/package2-web/results.json') -Raw | ConvertFrom-Json
        @{ 'Review:Package2AdminEmail'=$result.syntheticAccounts.tenant.email; 'Review:Package2OperatorEmail'=$result.syntheticAccounts.operator.email } | ConvertTo-Json | dotnet user-secrets set --project (Join-Path $taskRoot 'src/iMatch.Cartera.Web') *> $null
        if($LASTEXITCODE -ne 0){throw 'La prueba pasó, pero no se guardaron las cuentas sintéticas para revisión.'}
    }
    finally { Pop-Location }
} finally {
    Remove-Item Env:CARTERA_PLAYWRIGHT_PATH,Env:CARTERA_REVIEW_HOST_EMAIL,Env:CARTERA_REVIEW_HOST_PASSWORD,Env:CARTERA_REVIEW_TENANT_PASSWORD,Env:CARTERA_REVIEW_OPERATOR_PASSWORD -ErrorAction SilentlyContinue
}
