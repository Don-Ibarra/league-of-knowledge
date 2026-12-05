using System.Diagnostics;
using Serilog.Context;

namespace LeagueOfKnowledge.Api.Middleware;

/// <summary>
/// Asigna un correlation ID a cada request: respeta el que manda el cliente en <see cref="HeaderName"/>
/// si es válido o genera uno. Lo agrega a los logs, a la respuesta y a los ProblemDetails.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-ID";
    public const string ItemKey = "CorrelationId";
    private const int MaxLength = 64;

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = Sanitize(context.Request.Headers[HeaderName].ToString())
            ?? Activity.Current?.TraceId.ToString()
            ?? context.TraceIdentifier;

        context.Items[ItemKey] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty(ItemKey, correlationId))
        {
            await next(context);
        }
    }

    public static string? GetCorrelationId(HttpContext context) => context.Items[ItemKey] as string;

    // El valor viene del cliente y termina en logs y headers: se acepta solo si es corto y sin
    // caracteres especiales, para evitar inyección de logs o de headers.
    private static string? Sanitize(string value) =>
        value.Length is > 0 and <= MaxLength
        && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')
            ? value
            : null;
}
