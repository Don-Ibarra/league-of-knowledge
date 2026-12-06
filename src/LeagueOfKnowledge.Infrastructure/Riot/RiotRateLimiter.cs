using System.Collections.Concurrent;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace LeagueOfKnowledge.Infrastructure.Riot;

/// <summary>
/// Límites de la clave personal de Riot (§10.1, RF-02 CA4): dos ventanas deslizantes por host
/// (20/1 s y 90/120 s por defecto). Cada pedido espera turno en las dos; nunca se rechaza.
/// </summary>
internal sealed class RiotRateLimiter(IOptions<RiotOptions> options) : IDisposable
{
    private const int ShortWindowSegments = 10;
    private const int LongWindowSegments = 12;

    private readonly ConcurrentDictionary<string, Lazy<HostLimiter>> _hosts = new(StringComparer.OrdinalIgnoreCase);

    public async ValueTask WaitAsync(string host, CancellationToken cancellationToken)
    {
        var limiter = _hosts.GetOrAdd(host, _ => new Lazy<HostLimiter>(() => new HostLimiter(options.Value))).Value;

        // Primero la ventana larga: es la que más espera y así no se consume un permiso corto mientras tanto.
        using var longLease = await limiter.Long.AcquireAsync(1, cancellationToken);
        using var shortLease = await limiter.Short.AcquireAsync(1, cancellationToken);
    }

    public void Dispose()
    {
        foreach (var host in _hosts.Values.Where(h => h.IsValueCreated))
        {
            host.Value.Dispose();
        }
    }

    private sealed class HostLimiter(RiotOptions options) : IDisposable
    {
        public RateLimiter Long { get; } = Window(options.LongWindowLimit, options.LongWindow, LongWindowSegments);

        public RateLimiter Short { get; } = Window(options.ShortWindowLimit, options.ShortWindow, ShortWindowSegments);

        public void Dispose()
        {
            Long.Dispose();
            Short.Dispose();
        }

        private static SlidingWindowRateLimiter Window(int limit, TimeSpan window, int segments) => new(new SlidingWindowRateLimiterOptions
        {
            PermitLimit = limit,
            Window = window,
            SegmentsPerWindow = segments,
            QueueLimit = int.MaxValue,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true,
        });
    }
}
