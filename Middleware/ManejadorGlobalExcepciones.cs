using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace FacciStats;

public class ManejadorGlobalExcepciones(ILogger<ManejadorGlobalExcepciones> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext contexto, Exception excepcion, CancellationToken cancelacion)
    {
        var conflicto = excepcion is DbUpdateConcurrencyException ||
            excepcion is DbUpdateException { InnerException: MySqlException { Number: 1062 or 1451 or 1452 } };
        var estado = conflicto ? 409 : 500;
        logger.LogError(excepcion, "Error en {Metodo} {Recurso}", contexto.Request.Method, contexto.Request.Path.Value);
        contexto.Response.StatusCode = estado;
        await contexto.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = estado,
            Title = conflicto ? "El registro entra en conflicto con otros datos." : "Ocurrió un error interno.",
            Instance = contexto.Request.Path,
            Extensions = { ["correlationId"] = contexto.Items["CorrelationId"] }
        }, options: (System.Text.Json.JsonSerializerOptions?)null,
            contentType: "application/problem+json; charset=utf-8", cancellationToken: cancelacion);
        return true;
    }
}
