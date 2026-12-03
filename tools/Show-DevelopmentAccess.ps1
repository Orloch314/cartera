param([ValidateSet('Host','Tenant','Operator')][string]$Role='Host')
$ErrorActionPreference = 'Stop'
$secretFile = Join-Path $env:APPDATA 'Microsoft\UserSecrets\imatch-cartera-development-v1\secrets.json'
$settings = Get-Content -LiteralPath $secretFile -Raw | ConvertFrom-Json -AsHashtable
$emailKey = switch($Role) { 'Tenant' {if($settings['Review:Package3AdminEmail']){'Review:Package3AdminEmail'}else{'Review:Package2AdminEmail'}} 'Operator' {if($settings['Review:Package3OperatorEmail']){'Review:Package3OperatorEmail'}else{'Review:Package2OperatorEmail'}} default {'Bootstrap:Email'} }
$passwordKey = switch($Role) { 'Tenant' {'Review:TenantPassword'} 'Operator' {'Review:OperatorPassword'} default {'Bootstrap:Password'} }
$email = $settings[$emailKey]
if (!$email -or !$email.EndsWith('@ejemplo.test') -or !$settings[$passwordKey]) {
    throw 'No hay una cuenta sintética de revisión configurada. No se muestran credenciales de otras cuentas.'
}
Write-Output 'Acceso sintético de desarrollo — https://localhost:7246'
Write-Output ('Usuario: ' + $email)
Write-Output ('Contraseña: ' + $settings[$passwordKey])
