using System.Text;
using System.Threading.RateLimiting;
using FacciStats;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Microsoft.AspNetCore.HttpOverrides;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((contexto, configuracion) => configuracion
    .ReadFrom.Configuration(contexto.Configuration).Enrich.FromLogContext());
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ManejadorGlobalExcepciones>();
builder.Services.Configure<ForwardedHeadersOptions>(opciones =>
{
    opciones.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    foreach (var red in builder.Configuration.GetSection("ProxyConfiable:Redes").Get<string[]>() ?? [])
        opciones.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(red));
});
builder.Services.AddHealthChecks();
if (int.TryParse(builder.Configuration["PORT"], out var puerto))
    builder.WebHost.UseUrls($"http://0.0.0.0:{puerto}");

var connection = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Configura ConnectionStrings:DefaultConnection con Secret Manager o variables de entorno.");
builder.Services.AddDbContext<AppDbContext>(options => options.UseMySql(connection,
    new MySqlServerVersion(Version.Parse(builder.Configuration["MySql:Version"] ?? "8.0.36"))));
builder.Services.AddControllers();
builder.Services.AddScoped<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
builder.Services.AddScoped<ApiService>();
builder.Services.AddSingleton<CifradoService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddSingleton<ITokenService, TokenService>();

var jwtClave = builder.Configuration["Jwt:Clave"]
    ?? throw new InvalidOperationException("Configura Jwt:Clave con Secret Manager o variables de entorno.");
if (Encoding.UTF8.GetByteCount(jwtClave) < 32)
    throw new InvalidOperationException("Jwt:Clave debe tener al menos 32 bytes.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = builder.Configuration["Jwt:Emisor"],
        ValidateAudience = true,
        ValidAudience = builder.Configuration["Jwt:Audiencia"],
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtClave)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero,
        RoleClaimType = "role",
        NameClaimType = "name",
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
    };
});
builder.Services.AddAuthorization();

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, context, cancellationToken) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Pega el token del login, sin escribir Bearer."
        };
        foreach (var ruta in document.Paths)
        {
            var path = ruta.Value;
            if (path.Operations is null) continue;
            foreach (var entrada in path.Operations)
            {
                var operation = entrada.Value;
                var escritura = entrada.Key.ToString().ToUpperInvariant() is "POST" or "PUT" or "DELETE";
                var protegida = ruta.Key.StartsWith("/api/v1/usuarios", StringComparison.OrdinalIgnoreCase)
                    || ruta.Key == "/api/v1/auth/yo" || (escritura && ruta.Key != "/api/v1/auth/login");
                if (!protegida) continue;
                operation.Security = [new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference("Bearer", document)] = []
                }];
            }
        }
        return Task.CompletedTask;
    });
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "desconocido",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "desconocido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

var origenes = builder.Configuration.GetSection("Cors:Origenes").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddPolicy("FacciStats", policy =>
    policy.WithOrigins(origenes).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
if (builder.Configuration.GetValue<bool>("Database:AplicarMigraciones"))
    await InicializadorDatos.PrepararAsync(app.Services, app.Configuration);
app.UseForwardedHeaders();
app.UseMiddleware<ContextoPeticionMiddleware>();
app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "FacciStats v1");
        options.EnablePersistAuthorization();
    });
}
app.UseRouting();
app.UseCors("FacciStats");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous().DisableRateLimiting();
app.Run();
