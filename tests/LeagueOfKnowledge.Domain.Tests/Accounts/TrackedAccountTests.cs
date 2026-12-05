using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Domain.Tests.Accounts;

public class TrackedAccountTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    private static readonly Puuid UnPuuid = new(new string('p', 78));

    private static TrackedAccount Registrar() =>
        TrackedAccount.Register(UnPuuid, RiotId.Parse("DON IBARRA#TAXI"), Platform.LA2, Ahora);

    [Fact]
    public void Al_registrarse_queda_sin_sincronizar_y_sin_rango()
    {
        var cuenta = Registrar();

        cuenta.Id.Should().NotBeEmpty();
        cuenta.RegisteredAt.Should().Be(Ahora);
        cuenta.LastSyncedAt.Should().BeNull();
        cuenta.RankSnapshots.Should().BeEmpty();
        cuenta.PuuidHash.Should().Be(PuuidHash.From(UnPuuid));
    }

    [Fact]
    public void El_rango_actual_es_el_snapshot_mas_reciente_de_la_cola()
    {
        var cuenta = Registrar();
        cuenta.AddRankSnapshot(new RankSnapshot(Queue.Flex, Tier.Gold, Division.II, 40, 10, 8, Ahora.AddDays(1)));
        cuenta.AddRankSnapshot(new RankSnapshot(Queue.Flex, Tier.Gold, Division.I, 12, 14, 9, Ahora.AddDays(3)));
        cuenta.AddRankSnapshot(new RankSnapshot(Queue.Solo, Tier.Silver, Division.III, 70, 5, 6, Ahora.AddDays(2)));

        cuenta.CurrentRank(Queue.Flex)!.Division.Should().Be(Division.I);
        cuenta.CurrentRank(Queue.Solo)!.Tier.Should().Be(Tier.Silver);
    }

    [Fact]
    public void Sin_snapshots_de_una_cola_no_hay_rango_actual()
    {
        Registrar().CurrentRank(Queue.Solo).Should().BeNull();
    }

    [Fact]
    public void Marca_la_ultima_sincronizacion()
    {
        var cuenta = Registrar();

        cuenta.MarkSynced(Ahora.AddHours(1));

        cuenta.LastSyncedAt.Should().Be(Ahora.AddHours(1));
    }

    [Fact]
    public void No_se_puede_sincronizar_antes_de_registrarse()
    {
        var cuenta = Registrar();

        var accion = () => cuenta.MarkSynced(Ahora.AddHours(-1));

        accion.Should().Throw<DomainValidationException>();
    }
}

public class RankSnapshotTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(Tier.Master)]
    [InlineData(Tier.Grandmaster)]
    [InlineData(Tier.Challenger)]
    public void Las_ligas_apice_no_tienen_division(Tier liga)
    {
        new RankSnapshot(Queue.Solo, liga, null, 250, 100, 80, Ahora).Division.Should().BeNull();

        var accion = () => new RankSnapshot(Queue.Solo, liga, Division.I, 250, 100, 80, Ahora);
        accion.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Las_ligas_de_Hierro_a_Diamante_requieren_division()
    {
        var accion = () => new RankSnapshot(Queue.Solo, Tier.Gold, null, 10, 1, 1, Ahora);

        accion.Should().Throw<DomainValidationException>();
    }

    [Theory]
    [InlineData(-1, 0, 0)]
    [InlineData(0, -1, 0)]
    [InlineData(0, 0, -1)]
    public void Rechaza_LP_o_contadores_negativos(int lp, int victorias, int derrotas)
    {
        var accion = () => new RankSnapshot(Queue.Solo, Tier.Gold, Division.IV, lp, victorias, derrotas, Ahora);

        accion.Should().Throw<DomainValidationException>();
    }
}
