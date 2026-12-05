using System.Threading.RateLimiting;
using LeagueOfKnowledge.Api.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

namespace LeagueOfKnowledge.Api.Configuration;

public sealed class RateLimitingSettings
{
    public const string SectionName = "RateLimiting";

    public int GlobalPermitLimitPerMinute { get; init; } = 100;
    public int AskPermitLimitPerMinute { get; init; } = 10;
}

public static class RateLimitingSetup
{
    /// <summary>Política estricta para <c>POST /ask</c> (RF-14 CA5).</summary>
    public const string AskPolicy = "ask";

    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    /// <summary>OWASP API4: ventana fija por IP de cliente, global y por política.</summary>
    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        services.AddOptions<RateLimitingSettings>().BindConfiguration(RateLimitingSettings.SectionName);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                FixedWindowPerClient(context, Settings(context).GlobalPermitLimitPerMinute));

            options.AddPolicy(AskPolicy, context =>
                FixedWindowPerClient(context, Settings(context).AskPermitLimitPerMinute));

            options.OnRejected = WriteRejectionAsync;
        });

        return services;
    }

    private static RateLimitingSettings Settings(HttpContext context) =>
        context.RequestServices.GetRequiredService<IOptions<RateLimitingSettings>>().Value;

    private static RateLimitPartition<string> FixedWindowPerClient(HttpContext context, int permitLimit) =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "desconocido",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = Window,
                QueueLimit = 0,
            });

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var httpContext = context.HttpContext;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            httpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
        }

        var localizer = httpContext.RequestServices.GetRequiredService<IStringLocalizer<SharedResource>>();
        var problemDetailsService = httpContext.RequestServices.GetRequiredService<IProblemDetailsService>();

        await problemDetailsService.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Detail = localizer["RateLimitedDetail"],
            },
        });
    }
}
