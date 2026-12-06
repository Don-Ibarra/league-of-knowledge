using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LeagueOfKnowledge.Infrastructure.Riot;

/// <summary>
/// Cada intento pasa por <see cref="RiotRateLimiter"/>. Ante <c>429</c> espera lo que indica <c>Retry-After</c>
/// y reintenta (RF-02 CA4); si Riot sigue respondiendo <c>429</c>, devuelve la respuesta y el gateway la traduce.
/// </summary>
internal sealed partial class RiotRateLimitingHandler(
    RiotRateLimiter rateLimiter,
    IOptions<RiotOptions> options,
    TimeProvider timeProvider,
    ILogger<RiotRateLimitingHandler> logger) : DelegatingHandler
{
    /// <summary>Espera si Riot responde <c>429</c> sin <c>Retry-After</c>.</summary>
    private static readonly TimeSpan DefaultRetryAfter = TimeSpan.FromSeconds(2);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var host = request.RequestUri!.Host;
        for (var attempt = 0; ; attempt++)
        {
            await rateLimiter.WaitAsync(host, cancellationToken);
            var response = await base.SendAsync(request, cancellationToken);
            if (response.StatusCode != HttpStatusCode.TooManyRequests || attempt >= options.Value.MaxRateLimitedRetries)
            {
                return response;
            }

            var retryAfter = RetryAfter(response);
            LogRateLimited(logger, host, retryAfter.TotalSeconds, attempt + 1);
            response.Dispose();
            await Task.Delay(retryAfter, timeProvider, cancellationToken);
        }
    }

    private DateTimeOffset Now => timeProvider.GetUtcNow();

    private TimeSpan RetryAfter(HttpResponseMessage response) => response.Headers.RetryAfter switch
    {
        { Delta: { } delta } => delta,
        { Date: { } date } when date > Now => date - Now,
        _ => DefaultRetryAfter,
    };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Riot respondió 429 en {Host}; se reintenta en {Seconds} s (intento {Attempt})")]
    private static partial void LogRateLimited(ILogger logger, string host, double seconds, int attempt);
}
