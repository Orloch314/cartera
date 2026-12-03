param([string]$NodePath='node',[string]$PlaywrightPath='playwright',[switch]$Legacy)
$ErrorActionPreference='Stop'
$taskRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$review=Get-Content (Join-Path $env:APPDATA 'Microsoft\UserSecrets\imatch-cartera-development-v1\secrets.json') -Raw | ConvertFrom-Json -AsHashtable
try {
    $env:CARTERA_PLAYWRIGHT_PATH=$PlaywrightPath
    $env:CARTERA_REVIEW_HOST_EMAIL=$review['Bootstrap:Email'];$env:CARTERA_REVIEW_HOST_PASSWORD=$review['Bootstrap:Password']
    $env:CARTERA_REVIEW_TENANT_PASSWORD=$review['Review:TenantPassword'];$env:CARTERA_REVIEW_OPERATOR_PASSWORD=$review['Review:OperatorPassword']
    Push-Location $taskRoot
    try {
        $script=if($Legacy){'tests/web/package4-legacy.cjs'}else{'tests/web/package4.cjs'}
        & $NodePath $script
        if($LASTEXITCODE -ne 0){throw 'Falló la aceptación web de Paquete 4.'}
        if(!$Legacy){
            $result=Get-Content tmp/package4-web/results.json -Raw | ConvertFrom-Json
            @{'Review:Package4AdminEmail'=$result.accounts.admin;'Review:Package4OperatorEmail'=$result.accounts.operator;'Review:Package4ApproverEmail'=$result.accounts.approver} | ConvertTo-Json | dotnet user-secrets set --project src/iMatch.Cartera.Web *> $null
            if($LASTEXITCODE -ne 0){throw 'La prueba pasó, pero no se guardaron las cuentas sintéticas para revisión.'}
        }
    } finally {Pop-Location}
} finally {
    Remove-Item Env:CARTERA_PLAYWRIGHT_PATH,Env:CARTERA_REVIEW_HOST_EMAIL,Env:CARTERA_REVIEW_HOST_PASSWORD,Env:CARTERA_REVIEW_TENANT_PASSWORD,Env:CARTERA_REVIEW_OPERATOR_PASSWORD -ErrorAction SilentlyContinue
}
