using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Serilog.Context;

namespace FacciStats;

public class ContextoPeticionMiddleware(RequestDelegate siguiente, ILogger<ContextoPeticionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext contexto)
    {
        var correlationId = Guid.NewGuid().ToString("N");
        contexto.Items["CorrelationId"] = correlationId;
        contexto.Response.OnStarting(() =>
        {
            contexto.Response.Headers["X-Correlation-Id"] = correlationId;
            return Task.CompletedTask;
        });
        var ip = contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocido";
        var agente = contexto.Request.Headers.UserAgent.ToString().Replace("\r", "").Replace("\n", "");
        if (agente.Length > 200) agente = agente[..200];
        var huella = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{ip}|{agente}")))[..12];

        using (LogContext.PushProperty("CorrelationId", correlationId))
        using (LogContext.PushProperty("ClientIp", ip))
        using (LogContext.PushProperty("UserAgent", agente))
        using (LogContext.PushProperty("Huella", huella))
        {
            var reloj = Stopwatch.StartNew();
            try { await siguiente(contexto); }
            finally
            {
                var usuarioId = contexto.User.FindFirst("sub")?.Value ?? "anonimo";
                var nivel = contexto.Response.StatusCode == 403 ? LogLevel.Warning : LogLevel.Information;
                logger.Log(nivel, "{Metodo} {Recurso} respondió {Estado} en {DuracionMs} ms usuario={UsuarioId}",
                    contexto.Request.Method, contexto.Request.Path.Value, contexto.Response.StatusCode,
                    reloj.ElapsedMilliseconds, usuarioId);
            }
        }
    }
}
