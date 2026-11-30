# Informe EC4 - FacciStats

## 1. Riesgos y correcciones

1. Las escrituras del catálogo eran públicas: ahora POST, PUT y DELETE requieren JWT válido.
2. Cualquier cliente podía leer teléfonos descifrados y editar perfiles ajenos: el perfil es el recurso
   con dueño; GET/PUT por id exigen dueño o administrador. Listar, crear y eliminar usuarios es solo de
   Administrador. El DTO no acepta rol, hash ni id, evitando asignación de privilegios desde el cuerpo.
3. El login del RAR no emitía roles y faltaban CORS explícito y un manejador propio de errores:
   se añadió claim `role`, 5 intentos/IP/minuto, origen permitido por configuración y ProblemDetails
   con correlationId. Los detalles internos se conservan en logs, sin exponerlos en respuestas.

Se mantuvieron MySQL, PasswordHasher y AES-GCM para teléfono. La clave AES original se conserva.
También se actualizaron OpenAPI a 2.7.5 y MySqlConnector a 2.6.2 tras alertas de NuGet.

## 2. Pruebas de autenticación y autorización

Prueba final en Docker: 21 comprobaciones HTTP superadas con `scripts/comprobar-ec4.ps1`.
Se verificaron dueño, otro perfil, lista solo de administrador, JWT inválido, escritura anónima,
creación manual de evento, ranking, CORS permitido/rechazado, duplicado 409 y límite 429.

| Petición | Sin token | Usuario común | Administrador |
|---|---|---|---|
| GET /health | 200 | 200 | 200 |
| GET /api/v1/auth/yo | 401 | 200 | 200 |
| GET /api/v1/usuarios | 401 | 403 | 200 |
| GET/PUT perfil propio | 401 | 200 | 200 |
| GET/PUT perfil ajeno | 401 | 403 | 200 |
| POST /api/v1/eventos | 401 | 201 | 201 |

La tabla resume las reglas de acceso implementadas, comprobadas por el guion en los casos correspondientes.
Guion reproducible: `pwsh -File scripts/comprobar-ec4.ps1`. Se eliminan los registros temporales.
El JWT se firma con HMAC-SHA256 y valida firma, emisor, audiencia y expiración.
La sexta petición de login en un minuto debe devolver 429. CORS usa `Cors:Origenes`
(en Compose: `CORS_ORIGEN`; en Render: `Cors__Origenes__0`), sin comodín.

## 3. Logs y errores

Serilog escribe a consola y `logs/faccistats-YYYYMMDD.log`, con rotación diaria y retención de 14 archivos.
Middleware: correlationId nuevo por petición en `X-Correlation-Id`, IP, User-Agent acotado,
huella SHA-256 truncada de IP/agente, método, recurso, estado, duración y usuario.
Cada 403 se registra como Warning. No se registran cuerpos, contraseñas ni tokens.

Fragmento real del archivo del contenedor (fecha/hora UTC):

```text
2026-11-30 02:53:52.814 WRN cid=210edb9d61674fffbdb87c5513790b08 ip=172.18.0.1 ua=[FacciStats-EC4-Prueba] huella=3553E047CC2C GET /api/v1/usuarios respondió 403 en 1 ms usuario=4
```

`WRN` señala acceso prohibido; `cid` une respuesta y logs; `ip` es la dirección que ve Docker;
`ua` identifica el cliente de pruebas; `huella` resume IP/agente sin ser autenticación;
`GET` y la ruta identifican el recurso; `403` es la respuesta, `1 ms` su duración y `4` el usuario del JWT.
La API devuelve el mismo id en `X-Correlation-Id`. El hash y el teléfono cifrado se comprobaron
directamente en MySQL; el GET autorizado devuelve el teléfono descifrado y nunca el PasswordHash.

La prueba de error modifica solo el teléfono del usuario temporal en el MySQL de Compose para causar
un fallo de descifrado: verifica 500 con ProblemDetails sin pila y después restaura y elimina el dato.

## 4. Docker, publicación y pendientes

Dockerfile de dos etapas, runtime sin root, puerto 8080 y HEALTHCHECK. Compose levanta MySQL 8 y API;
espera salud de MySQL, aplica migraciones y crea el administrador desde variables privadas.
`.env`, `bin/`, `obj/`, `logs/` y archivos comprimidos quedan excluidos del repositorio y de la imagen.
Los encabezados reenviados solo se aceptan desde proxies conocidos configurados.

Imagen pública: `docker.io/srpalomon/faccistats:ec4`.
URL: https://hub.docker.com/r/srpalomon/faccistats
Publicación y acceso anónimo al manifiesto verificados con HTTP 200.
Digest final: `sha256:01ea4e450fb59c77fe06a24df3fbb2c86a578355a17bcbf8f19fe81f8da8114f`.
API y MySQL de Compose en estado healthy; `/health` local devuelve 200. Compilación sin advertencias.
Render: cuenta disponible; pendiente de crear MySQL gratuito en la nube y verificar URL `/health` con 200.
El acceso automático al navegador integrado falló con `failed to write kernel assets: El sistema no puede encontrar la ruta especificada. (os error 3)`.
No se declara completo el despliegue sin esas comprobaciones. `/health` indica vida del proceso HTTP.
Commits separados por partes 1, 2, 3 y 4. La defensa individual y el cambio en vivo corresponden al estudiante.
