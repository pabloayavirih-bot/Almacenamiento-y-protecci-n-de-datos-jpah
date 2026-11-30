$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$rutaSecretos = Join-Path $env:APPDATA 'Microsoft\UserSecrets\facci-stats-jpah\secrets.json'
$secretos = if (Test-Path $rutaSecretos) { Get-Content $rutaSecretos -Raw | ConvertFrom-Json -AsHashtable } else { @{} }
if (!$secretos['ConnectionStrings:DefaultConnection']) {
    throw 'Configura primero ConnectionStrings:DefaultConnection con dotnet user-secrets set.'
}
function NuevaClave { [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32)) }
if (!$secretos['Cifrado:Clave']) { $secretos['Cifrado:Clave'] = NuevaClave }
if (!$secretos['Jwt:Clave']) { $secretos['Jwt:Clave'] = NuevaClave }
if (!$secretos['Admin:Email']) { $secretos['Admin:Email'] = 'admin@faccistats.local' }
if (!$secretos['Admin:Password']) { $secretos['Admin:Password'] = NuevaClave }
$secretos['Database:AplicarMigraciones'] = 'true'
foreach ($nombre in @('Cifrado:Clave', 'Jwt:Clave', 'Admin:Email', 'Admin:Password', 'Database:AplicarMigraciones')) {
    dotnet user-secrets set $nombre $secretos[$nombre] | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "No se pudo configurar $nombre" }
}
if (!(Test-Path '.env')) {
    $contenido = @(
        "MYSQL_ROOT_PASSWORD=$(NuevaClave)",
        "MYSQL_PASSWORD=$(NuevaClave)",
        "JWT_CLAVE=$($secretos['Jwt:Clave'])",
        "CIFRADO_CLAVE=$($secretos['Cifrado:Clave'])",
        "ADMIN_EMAIL=$($secretos['Admin:Email'])",
        "ADMIN_PASSWORD=$($secretos['Admin:Password'])",
        'CORS_ORIGEN=http://localhost:5173'
    )
    [IO.File]::WriteAllLines((Join-Path (Get-Location) '.env'), $contenido)
}
Write-Output 'Configuración local lista. Las credenciales iniciales están en .env, excluido de Git.'
