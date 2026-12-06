using System.Collections.Concurrent;
using LeagueOfKnowledge.Application.Abstractions;
using Microsoft.Extensions.Caching.Memory;

namespace LeagueOfKnowledge.Infrastructure.Caching;

/// <summary>
/// Cache de reportes en memoria por cuenta + versión de datos (§10.3). Invalidar sube la versión: las entradas
/// viejas quedan inalcanzables y expiran solas, sin tener que recorrer el cache para borrarlas.
/// </summary>
public sealed class MemoryReportCache(IMemoryCache cache) : IReportCache
{
    public static readonly TimeSpan Expiration = TimeSpan.FromHours(1);

    private readonly ConcurrentDictionary<Guid, long> _accountVersions = new();
    private long _globalVersion;

    public async Task<T> GetOrCreateAsync<T>(
        Guid accountId, string key, Func<CancellationToken, Task<T>> factory, CancellationToken cancellationToken)
    {
        var cacheKey = CacheKey(accountId, key);
        if (cache.TryGetValue(cacheKey, out T? cached) && cached is not null)
        {
            return cached;
        }

        var value = await factory(cancellationToken);
        cache.Set(cacheKey, value, Expiration);
        return value;
    }

    public void Invalidate(Guid accountId) => _accountVersions.AddOrUpdate(accountId, 1, (_, version) => version + 1);

    public void InvalidateAll() => Interlocked.Increment(ref _globalVersion);

    private string CacheKey(Guid accountId, string key) =>
        $"report:{Interlocked.Read(ref _globalVersion)}:{accountId}:{_accountVersions.GetValueOrDefault(accountId)}:{key}";
}
