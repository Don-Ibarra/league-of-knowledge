namespace LeagueOfKnowledge.Api.Middleware;

/// <summary>
/// Headers de seguridad en todas las respuestas, también en las de error (OWASP API8). La Api solo devuelve JSON:
/// no hace falta una Content-Security-Policy, que además rompería Swagger UI. La del cliente la pone nginx.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            return Task.CompletedTask;
        });

        return next(context);
    }
}
