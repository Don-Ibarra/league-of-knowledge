using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Tests.Builders;

namespace LeagueOfKnowledge.Application.Tests.Soporte;

/// <summary>Datos y dobles comunes: la cuenta analizada es la de <see cref="MatchBuilder.CuentaHash"/>.</summary>
public static class Escenario
{
    public static readonly DateTimeOffset Ahora = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    public static readonly Puuid PuuidCuenta = new(new string('c', Puuid.Length));

    public static readonly RiotId RiotIdCuenta = RiotId.Parse("DON IBARRA#TAXI");

    public static TrackedAccount Cuenta() =>
        TrackedAccount.Register(PuuidCuenta, RiotIdCuenta, Platform.LA2, Ahora.AddDays(-30));

    public static IClock Reloj()
    {
        var reloj = Substitute.For<IClock>();
        reloj.UtcNow.Returns(Ahora);
        return reloj;
    }
}

/// <summary>Cache que siempre calcula y registra las claves pedidas.</summary>
public sealed class CacheSinMemoria : IReportCache
{
    public List<(Guid AccountId, string Key)> Pedidos { get; } = [];

    public List<Guid> Invalidadas { get; } = [];

    public int InvalidacionesTotales { get; private set; }

    public Task<T> GetOrCreateAsync<T>(Guid accountId, string key, Func<CancellationToken, Task<T>> factory, CancellationToken cancellationToken)
    {
        Pedidos.Add((accountId, key));
        return factory(cancellationToken);
    }

    public void Invalidate(Guid accountId) => Invalidadas.Add(accountId);

    public void InvalidateAll() => InvalidacionesTotales++;
}
