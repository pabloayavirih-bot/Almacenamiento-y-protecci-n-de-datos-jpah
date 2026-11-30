param([string]$BaseUrl = 'http://localhost:8080')
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$config = @{}
Get-Content '.env' | ForEach-Object {
    if ($_ -match '^([^#=]+)=(.*)$') { $config[$matches[1]] = $matches[2] }
}
$resultados = [Collections.Generic.List[object]]::new()
function Peticion($Metodo, $Ruta, $Datos = $null, $Token = '', $Extras = @{}) {
    $parametros = @{ Uri = "$BaseUrl$Ruta"; Method = $Metodo; SkipHttpErrorCheck = $true; Headers = @{ 'User-Agent' = 'FacciStats-EC4-Prueba' } }
    if ($Token) { $parametros.Headers.Authorization = "Bearer $Token" }
    foreach ($clave in $Extras.Keys) { $parametros.Headers[$clave] = $Extras[$clave] }
    if ($null -ne $Datos) { $parametros.Body = $Datos | ConvertTo-Json; $parametros.ContentType = 'application/json' }
    $respuesta = Invoke-WebRequest @parametros
    [pscustomobject]@{
        StatusCode = $respuesta.StatusCode
        Headers = $respuesta.Headers
        Content = if ($respuesta.Content -is [byte[]]) {
            [Text.Encoding]::UTF8.GetString($respuesta.Content)
        } else { $respuesta.Content }
    }
}
function Comprobar($Nombre, $Respuesta, $Esperado) {
    $resultados.Add([pscustomobject]@{ prueba = $Nombre; esperado = $Esperado; obtenido = [int]$Respuesta.StatusCode; correlationId = ($Respuesta.Headers['X-Correlation-Id'] -join '') })
    if ($Respuesta.StatusCode -ne $Esperado) { throw "$Nombre esperaba $Esperado y recibió $($Respuesta.StatusCode)" }
}
$usuarioId = $null
$eventoId = $null
$tokenAdmin = ''
try {
    Comprobar 'Salud pública' (Peticion GET '/health') 200
    Comprobar 'Perfil sin token' (Peticion GET '/api/v1/auth/yo') 401
    Comprobar 'Escritura sin token' (Peticion POST '/api/v1/eventos' @{ nombre='Prueba'; fecha='2026-11-29T12:00:00'; faccionGanadora='Rebelde' }) 401
    $login = Peticion POST '/api/v1/auth/login' @{ email=$config.ADMIN_EMAIL; password=$config.ADMIN_PASSWORD }
    Comprobar 'Login administrador' $login 200
    $tokenAdmin = ($login.Content | ConvertFrom-Json).token
    $yoAdmin = (Peticion GET '/api/v1/auth/yo' $null $tokenAdmin).Content | ConvertFrom-Json
    if ($yoAdmin.rol -ne 'Administrador') { throw 'El JWT no contiene el rol administrador.' }
    $password = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
    $datosUsuario = @{ nombre='Prueba EC4 temporal'; email="ec4-$([Guid]::NewGuid().ToString('N'))@example.com"; password=$password; telefono='70000001' }
    $creado = Peticion POST '/api/v1/usuarios' $datosUsuario $tokenAdmin
    Comprobar 'Crear usuario común' $creado 201
    $usuarioId = ($creado.Content | ConvertFrom-Json).id
    $loginUsuario = Peticion POST '/api/v1/auth/login' @{ email=$datosUsuario.email; password=$password }
    Comprobar 'Login usuario' $loginUsuario 200
    if (($loginUsuario.Content | ConvertFrom-Json).rol -ne 'Usuario') { throw 'El nuevo usuario recibió un rol incorrecto.' }
    $tokenUsuario = ($loginUsuario.Content | ConvertFrom-Json).token
    $propio = Peticion GET "/api/v1/usuarios/$usuarioId" $null $tokenUsuario
    Comprobar 'Usuario consulta su perfil' $propio 200
    if (($propio.Content | ConvertFrom-Json).telefono -ne '70000001' -or $propio.Content -match 'passwordHash') { throw 'Respuesta de datos sensibles incorrecta.' }
    Comprobar 'Usuario consulta otro perfil' (Peticion GET "/api/v1/usuarios/$($yoAdmin.id)" $null $tokenUsuario) 403
    Comprobar 'Usuario modifica otro perfil' (Peticion PUT "/api/v1/usuarios/$($yoAdmin.id)" $datosUsuario $tokenUsuario) 403
    Comprobar 'Usuario lista todos los perfiles' (Peticion GET '/api/v1/usuarios' $null $tokenUsuario) 403
    Comprobar 'Administrador lista perfiles' (Peticion GET '/api/v1/usuarios' $null $tokenAdmin) 200
    Comprobar 'Administrador consulta perfil ajeno' (Peticion GET "/api/v1/usuarios/$usuarioId" $null $tokenAdmin) 200
    Comprobar 'Dueño modifica su perfil' (Peticion PUT "/api/v1/usuarios/$usuarioId" $datosUsuario $tokenUsuario) 200
    if ($BaseUrl -eq 'http://localhost:8080') {
        $sql = "SELECT (Telefono <> '70000001'), (PasswordHash LIKE 'AQAAAA%') FROM Usuarios WHERE Id=$usuarioId;"
        $seguridad = docker compose exec -T db sh -c 'MYSQL_PWD="$MYSQL_PASSWORD" mysql -u "$MYSQL_USER" "$MYSQL_DATABASE" -N -e "$1"' -- $sql
        if ($LASTEXITCODE -ne 0 -or ($seguridad -join '') -notmatch '1\s+1') { throw 'MySQL no confirmó cifrado/hash.' }
        $sql = "UPDATE Usuarios SET Telefono='dato-invalido' WHERE Id=$usuarioId;"
        $null = docker compose exec -T db sh -c 'MYSQL_PWD="$MYSQL_PASSWORD" mysql -u "$MYSQL_USER" "$MYSQL_DATABASE" -e "$1"' -- $sql
        $errorControlado = Peticion GET "/api/v1/usuarios/$usuarioId" $null $tokenUsuario
        Comprobar 'ProblemDetails ante fallo de descifrado' $errorControlado 500
        New-Item -ItemType Directory -Force tmp | Out-Null
        $errorControlado.Content | Set-Content 'tmp/ec4-problem-details.json'
        $problema = $errorControlado.Content | ConvertFrom-Json
        if (!$problema.correlationId -or $errorControlado.Content -match 'stackTrace|FormatException|System\.') { throw 'El error filtró detalles internos.' }
        Comprobar 'Restaurar teléfono temporal' (Peticion PUT "/api/v1/usuarios/$usuarioId" $datosUsuario $tokenUsuario) 200
    }
    Comprobar 'Correo duplicado' (Peticion POST '/api/v1/usuarios' $datosUsuario $tokenAdmin) 409
    $evento = Peticion POST '/api/v1/eventos' @{ nombre='Prueba EC4 temporal'; fecha='2026-11-29T12:00:00'; faccionGanadora='Rebelde' } $tokenUsuario
    Comprobar 'Usuario crea evento manual' $evento 201
    $eventoId = ($evento.Content | ConvertFrom-Json).id
    Comprobar 'Ranking con eventos' (Peticion GET '/api/v1/facciones/ranking?criterio=eventosGanados') 200
    $permitido = Peticion GET '/api/v1/personajes' $null '' @{ Origin = $config.CORS_ORIGEN }
    if (($permitido.Headers['Access-Control-Allow-Origin'] -join '') -ne $config.CORS_ORIGEN) { throw 'CORS no acepta el origen configurado.' }
    $prohibido = Peticion GET '/api/v1/personajes' $null '' @{ Origin = 'https://origen-no-permitido.example' }
    if ($prohibido.Headers.ContainsKey('Access-Control-Allow-Origin')) { throw 'CORS acepta un origen no configurado.' }
    Comprobar 'CORS origen autorizado' $permitido 200
    Comprobar 'Token inválido' (Peticion GET '/api/v1/auth/yo' $null 'invalido') 401
    1..6 | ForEach-Object { $limite = Peticion POST '/api/v1/auth/login' @{ email='noexiste@example.com'; password='incorrecta' } }
    Comprobar 'Límite del login' $limite 429
} finally {
    if ($eventoId -and $tokenAdmin) { $null = Peticion DELETE "/api/v1/eventos/$eventoId" $null $tokenAdmin }
    if ($usuarioId -and $tokenAdmin) { $null = Peticion DELETE "/api/v1/usuarios/$usuarioId" $null $tokenAdmin }
    New-Item -ItemType Directory -Force tmp | Out-Null
    $resultados | ConvertTo-Json | Set-Content 'tmp/ec4-resultados.json'
    $resultados | Format-Table prueba,esperado,obtenido -AutoSize
}
