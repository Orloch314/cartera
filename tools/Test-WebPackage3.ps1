param([string]$NodePath='node',[string]$PlaywrightPath='playwright',[switch]$Resume)
$ErrorActionPreference='Stop'
$taskRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$review=Get-Content (Join-Path $env:APPDATA 'Microsoft\UserSecrets\imatch-cartera-development-v1\secrets.json') -Raw | ConvertFrom-Json -AsHashtable
try {
    $env:CARTERA_PLAYWRIGHT_PATH=$PlaywrightPath
    $env:CARTERA_REVIEW_HOST_EMAIL=$review['Bootstrap:Email'];$env:CARTERA_REVIEW_HOST_PASSWORD=$review['Bootstrap:Password']
    $env:CARTERA_REVIEW_TENANT_PASSWORD=$review['Review:TenantPassword'];$env:CARTERA_REVIEW_OPERATOR_PASSWORD=$review['Review:OperatorPassword']
    $env:CARTERA_P3_RESUME=if($Resume){'1'}else{'0'}
    Push-Location $taskRoot
    try {
        & $NodePath tests/web/package3.cjs
        if($LASTEXITCODE -ne 0){throw 'Falló la aceptación web de Paquete 3.'}
        $result=Get-Content tmp/package3-web/results.json -Raw | ConvertFrom-Json
        @{'Review:Package3AdminEmail'=$result.accounts.admin;'Review:Package3OperatorEmail'=$result.accounts.operator} | ConvertTo-Json | dotnet user-secrets set --project src/iMatch.Cartera.Web *> $null
        if($LASTEXITCODE -ne 0){throw 'La prueba pasó, pero no se guardaron las cuentas sintéticas para revisión.'}
    } finally {Pop-Location}
} finally {
    Remove-Item Env:CARTERA_PLAYWRIGHT_PATH,Env:CARTERA_REVIEW_HOST_EMAIL,Env:CARTERA_REVIEW_HOST_PASSWORD,Env:CARTERA_REVIEW_TENANT_PASSWORD,Env:CARTERA_REVIEW_OPERATOR_PASSWORD,Env:CARTERA_P3_RESUME -ErrorAction SilentlyContinue
}
