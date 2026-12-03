$ErrorActionPreference = 'Stop'
$secretFile = Join-Path $env:APPDATA 'Microsoft\UserSecrets\imatch-cartera-development-v1\secrets.json'
$settings = Get-Content -LiteralPath $secretFile -Raw | ConvertFrom-Json -AsHashtable
$email = $settings['Bootstrap:Email']
if (!$email -or !$email.EndsWith('@ejemplo.test') -or !$settings['Bootstrap:Password']) {
    throw 'No hay una cuenta sintética de revisión configurada. No se muestran credenciales de otras cuentas.'
}
Write-Output 'Acceso sintético de desarrollo — https://localhost:7246'
Write-Output ('Usuario: ' + $email)
Write-Output ('Contraseña: ' + $settings['Bootstrap:Password'])
