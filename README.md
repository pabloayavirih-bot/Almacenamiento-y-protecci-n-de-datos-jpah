# FacciStats API

## EC4: seguridad, autenticación, logs y Docker

Los avances de tu RAR se integraron al proyecto galáctico con roles y acceso al perfil por dueño.
Los GET del catálogo son públicos. Las escrituras de personajes, cartas y eventos requieren JWT.
`GET /api/v1/usuarios` y la creación/eliminación de usuarios requieren rol `Administrador`.
Un usuario común solo consulta y modifica su propio perfil. El rol no se acepta en el DTO de usuario.

### Ejecutar localmente (PowerShell 7)

Con la conexión MySQL y la clave de cifrado originales en Secret Manager:

```powershell
pwsh -File scripts/configurar-local.ps1
dotnet run
```

El script conserva la clave de cifrado existente, genera la clave JWT y las credenciales del administrador,
y crea `.env` para Docker (ignorado por Git). Consulta `ADMIN_EMAIL` y `ADMIN_PASSWORD` en ese archivo privado.
`Database:AplicarMigraciones=true` aplica las migraciones y crea un administrador si aún no hay ninguno.
Los usuarios existentes reciben el rol `Usuario`. Ninguna cuenta existente se eleva automáticamente.
En Swagger ejecuta el login y pega el token devuelto en **Authorize**. No incluyas el prefijo Bearer.

### Docker con MySQL

```powershell
docker compose up --build -d
curl.exe http://localhost:8080/health
pwsh -File scripts/comprobar-ec4.ps1
docker compose logs api
docker compose stop
```

Compose usa una base nueva en un volumen separado, MySQL en `localhost:3307` y API en `localhost:8080`.
El contenedor usa Production: Swagger se consulta con `dotnet run` local en Development.
Los datos se conservan al parar los contenedores; no uses `down -v` si quieres conservarlos.
El límite es de 5 intentos de login y 60 peticiones generales por IP/minuto. `/health` no se limita.
El script de comprobación crea y elimina sus propios registros temporales y guarda el resultado en `tmp/`.
Si se ejecuta repetidamente dentro del mismo minuto puede recibir 429 antes de completar el login.

### Render (imagen existente)

1. Imagen: `docker.io/srpalomon/faccistats:ec4` (debe ser pública).
2. En Render: **New > Web Service > Existing Image**, plan gratuito y Health Check Path `/health`.
3. Configura `PORT=8080`, `ASPNETCORE_ENVIRONMENT=Production`, `Jwt__Clave`, `Cifrado__Clave`,
   `Jwt__Emisor=FacciStats`, `Jwt__Audiencia=FacciStatsClientes`, `Cors__Origenes__0` con tu origen exacto.
4. Para usar datos en Render necesitas un MySQL accesible desde la nube y su cadena en
   `ConnectionStrings__DefaultConnection`. `localhost` y `db` de Compose no son accesibles desde Render.
   Para la nube utiliza TLS con verificación del certificado según tu proveedor.
5. `Database__AplicarMigraciones=true`, `Admin__Email` y `Admin__Password` crean el esquema y el administrador.
   Usa siempre la misma clave AES para leer datos que ya estaban cifrados.
6. Si hay un proxy conocido, configura su red real con `ProxyConfiable__Redes__0`.
   No se confía indiscriminadamente en cualquier cabecera de IP recibida de Internet.

`/health` es una comprobación de que el proceso HTTP está vivo; no certifica por sí sola acceso a MySQL.
Estado de las pruebas y del despliegue: `informe.md`.

API REST en ASP.NET Core para personajes, cartas, eventos y estadísticas por facción. Cumple la propuesta mediante los endpoints `/api/v1/facciones` y `/api/v1/estadisticas/generales`; incluye filtros, ranking, comparación y paginación.

## Estructura

```text
FacciStats/
├── Controllers/   # Endpoints de la API
├── Data/          # AppDbContext y configuración EF Core
├── Dtos/          # Requests y respuestas de la API
├── Migrations/    # Historial de cambios de MySQL
├── Models/        # Personaje, Carta, Evento y Usuario
├── Properties/    # Perfil de ejecución local
├── Services/      # Cifrado AES-GCM y estadísticas
├── FacciStats.http
├── Program.cs
├── README.md
└── USO_DE_IA.md
```

## Preparación

### Requisitos previos

- .NET SDK 10: comprobar con `dotnet --version`.
- MySQL Server 8.0 activo en el puerto `3306` (la aplicación está configurada para MySQL `8.0.36`). Este proyecto no usa MariaDB ni XAMPP.
- Herramienta `dotnet-ef`: instalarla si `dotnet ef` no se reconoce con `dotnet tool install --global dotnet-ef`.
- Una base y un usuario local de MySQL con permisos sobre esa base.

Crear la base y usuario MySQL, luego ejecutar:

```powershell
dotnet restore
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=facci_stats_db;User=facci_user;Password=TU_CLAVE"
dotnet user-secrets set "Cifrado:Clave" "PEGA_UNA_CLAVE_BASE64_DE_32_BYTES"
dotnet ef database update
dotnet run
```

La clave AES se genera en PowerShell con:

```powershell
$bytes = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes); [Convert]::ToBase64String($bytes)
```

No hay secretos en `appsettings.json`. Los usuarios guardan contraseñas como hash y el teléfono se cifra con AES-GCM en MySQL y se descifra únicamente al responder la API. Las migraciones versionan cada cambio del esquema.

El personaje conserva la estructura trabajada en el catálogo galáctico anterior: nombre, especie, facción, afiliación, estado, sensibilidad a la Fuerza e imagen. Al aplicar la migración más reciente se cargan seis personajes, seis cartas y cuatro eventos de ejemplo.

## Comprobación antes de entregar

```powershell
dotnet build
dotnet ef migrations list
dotnet ef database update
dotnet run
```

En Swagger prueba un personaje y un usuario con teléfono. En MySQL los campos `Telefono` y `PasswordHash` no deben mostrar el texto original; las respuestas GET sí deben devolver el teléfono que la API descifra.
