using System.Diagnostics;
using LeagueOfKnowledge.Api.Localization;
using LeagueOfKnowledge.Api.Middleware;
using Microsoft.Extensions.Localization;

namespace LeagueOfKnowledge.Api.Configuration;

public static class ProblemDetailsSetup
{
    /// <summary>
    /// Todos los errores (excepciones, 404 de routing, 429 del rate limiter, versionado) salen como
    /// ProblemDetails con título localizado, <c>instance</c>, <c>traceId</c> y <c>correlationId</c>.
    /// </summary>
    public static IServiceCollection AddApiProblemDetails(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var httpContext = context.HttpContext;
            var problem = context.ProblemDetails;
            var status = problem.Status ?? httpContext.Response.StatusCode;

            var localizer = httpContext.RequestServices.GetRequiredService<IStringLocalizer<SharedResource>>();
            var title = localizer[$"Status{status}"];
            if (!title.ResourceNotFound)
            {
                problem.Title = title.Value;
            }

            problem.Instance ??= httpContext.Request.Path;
            problem.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;

            if (CorrelationIdMiddleware.GetCorrelationId(httpContext) is { } correlationId)
            {
                problem.Extensions["correlationId"] = correlationId;
            }
        });

        services.AddExceptionHandler<GlobalExceptionHandler>();

        return services;
    }
}
