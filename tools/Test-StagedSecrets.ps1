param([string]$UserSecretsId='imatch-cartera-development-v1')
$ErrorActionPreference='Stop'
$taskRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$known=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$envFile=Join-Path $taskRoot '.env'
if(Test-Path -LiteralPath $envFile){foreach($line in [IO.File]::ReadAllLines($envFile)){if($line -match '^[A-Z_]*PASSWORD=(.{12,})$'){[void]$known.Add($Matches[1])}}}
$secretFile=Join-Path $env:APPDATA "Microsoft\UserSecrets\$UserSecretsId\secrets.json"
if(Test-Path -LiteralPath $secretFile){
    $settings=Get-Content -LiteralPath $secretFile -Raw | ConvertFrom-Json -AsHashtable
    foreach($entry in $settings.GetEnumerator()){
        if($entry.Key -match '(?i)password|secret|token|connection' -and $entry.Value -is [string] -and $entry.Value.Length -ge 12){
            [void]$known.Add($entry.Value)
            foreach($match in [regex]::Matches($entry.Value,'(?i)(?:Password|Pwd)\s*=\s*([^;]+)')){if($match.Groups[1].Value.Length -ge 12){[void]$known.Add($match.Groups[1].Value)}}
        }
    }
}
Push-Location $taskRoot
try{
    $paths=@(& git -c core.quotepath=false ls-files)
    if($LASTEXITCODE -ne 0){throw 'No se pudo consultar el índice Git.'}
    $violations=[Collections.Generic.List[string]]::new();$checked=0
    foreach($path in $paths){
        if($path -match '(^|/)(\.env($|\.)|secrets\.json$|storage/|tmp/|uploads/|exports/|TestResults/)' -or $path -match '\.(pfx|p12|pem|key|dump|bak|trx|csv|tsv|log)$'){$violations.Add("Ruta operativa/sensible: $path")}
        if([IO.Path]::GetExtension($path) -in '.png','.jpg','.jpeg','.ico','.woff','.woff2'){continue}
        $content=(& git show ":$path" 2>$null) -join "`n"
        if($LASTEXITCODE -ne 0){throw "No se pudo leer el contenido indexado: $path"}
        $checked++
        foreach($value in $known){if($content.Contains($value)){$violations.Add("Credencial local conocida: $path");break}}
        if($content -match '-----BEGIN (RSA |EC |OPENSSH )?PRIVATE KEY-----'){$violations.Add("Clave privada: $path")}
    }
    if($violations.Count){throw ($violations -join "`n")}
    Write-Output "Índice revisado: $($paths.Count) rutas, $checked archivos de texto; sin credenciales locales conocidas, claves privadas ni archivos operativos prohibidos."
}finally{Pop-Location}
