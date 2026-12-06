using System.Threading.Channels;
using LeagueOfKnowledge.Application.Abstractions;

namespace LeagueOfKnowledge.Infrastructure.Sync;

/// <summary>
/// Cola en memoria de jobs de sincronización (ADR-005). Acotada: si se llena, el que encola espera.
/// No sobrevive a un reinicio; para eso <see cref="SyncWorker"/> re-encola los jobs activos al iniciar.
/// </summary>
internal sealed class SyncQueue : ISyncQueue
{
    public const int Capacity = 100;

    private readonly Channel<Guid> _channel = Channel.CreateBounded<Guid>(new BoundedChannelOptions(Capacity)
    {
        FullMode = BoundedChannelFullMode.Wait,
        SingleReader = true,
    });

    public ValueTask EnqueueAsync(Guid syncJobId, CancellationToken cancellationToken) =>
        _channel.Writer.WriteAsync(syncJobId, cancellationToken);

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken cancellationToken) => _channel.Reader.ReadAllAsync(cancellationToken);
}
