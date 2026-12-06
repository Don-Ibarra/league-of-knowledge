using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Tests.Builders;
using LeagueOfKnowledge.Domain.Tests.Fixtures;

namespace LeagueOfKnowledge.Domain.Tests.Analysis;

public class SegmenterTests
{
    private const int Brand = 63;
    private const int Jinx = 222;

    private static readonly Segmenter Segmenter = new(SampleThresholds.Default);

    private static ChampionClass? ClaseDe(int championId, Role rol) => (championId, rol) switch
    {
        (Brand, Role.Support) => ChampionClass.Support,
        (Brand, _) => ChampionClass.Mage,
        (Jinx, _) => ChampionClass.Marksman,
        _ => null,
    };

    private static IEnumerable<Match> Partidas(int cantidad, Role rol, int ganadas, int campeon = Brand, Queue cola = Queue.Flex) =>
        Enumerable.Range(0, cantidad).Select(i => MatchBuilder.Nueva()
            .EnCola(cola)
            .Empezada(MatchBuilder.FechaBase.AddHours(i))
            .ConCuenta(rol, gana: i < ganadas, ajuste: p => p.ConCampeon(campeon))
            .Build());

    private static SegmentationReport Segmentar(IEnumerable<Match> partidas, Period? periodo = null) =>
        Segmenter.Segment(partidas, MatchBuilder.CuentaHash, ClaseDe, periodo);

    [Fact]
    public void Excluye_los_remakes_antes_de_clasificar_por_rol()
    {
        var remakeSinRol = MatchBuilder.Nueva().Remake().ConCuenta(Role.Mid, ajuste: p => p.ConRol(null)).Build();

        var informe = Segmentar(Partidas(3, Role.Mid, 2).Append(remakeSinRol));

        informe.RemakesExcluded.Should().Be(1);
        informe.Unclassifiable.Should().Be(0, "un remake sin rol se cuenta como remake, no como no clasificable");
        informe.StatsFor(Segment.ForRole(Role.Mid))!.WinRate.Games.Should().Be(3);
    }

    [Fact]
    public void Informa_las_partidas_validas_sin_rol_como_no_clasificables()
    {
        var sinRol = MatchBuilder.Nueva().ConCuenta(Role.Mid, ajuste: p => p.ConRol(null)).Build();

        var informe = Segmentar(Partidas(2, Role.Mid, 1).Append(sinRol));

        informe.Unclassifiable.Should().Be(1);
        informe.ValidGames.Should().Be(2);
    }

    [Fact]
    public void Agrupa_por_rol_con_victorias_derrotas_y_victorias_netas()
    {
        var informe = Segmentar(Partidas(10, Role.Jungle, 7).Concat(Partidas(4, Role.Support, 1)));

        var jungla = informe.StatsFor(Segment.ForRole(Role.Jungle))!;
        jungla.WinRate.Wins.Should().Be(7);
        jungla.WinRate.Losses.Should().Be(3);
        jungla.NetWins.Should().Be(4);
        informe.StatsFor(Segment.ForRole(Role.Support))!.NetWins.Should().Be(-2);
    }

    [Fact]
    public void Agrupa_por_clase_de_campeon_dentro_de_cada_rol()
    {
        var informe = Segmentar(Partidas(6, Role.Bottom, 5, Brand).Concat(Partidas(4, Role.Bottom, 1, Jinx)));

        informe.StatsFor(new Segment(Role: Role.Bottom, ChampionClass: ChampionClass.Mage))!.NetWins.Should().Be(4);
        informe.StatsFor(new Segment(Role: Role.Bottom, ChampionClass: ChampionClass.Marksman))!.NetWins.Should().Be(-2);
    }

    [Fact]
    public void Un_campeon_sin_clase_conocida_cuenta_para_el_rol_pero_no_para_ninguna_clase()
    {
        var informe = Segmentar(Partidas(3, Role.Top, 2, campeon: 9999));

        informe.StatsFor(Segment.ForRole(Role.Top))!.WinRate.Games.Should().Be(3);
        informe.Stats.Should().NotContain(s => s.Segment.ChampionClass != null);
    }

    [Fact]
    public void La_clase_del_campeon_depende_del_rol_en_que_se_jugo()
    {
        var informe = Segmentar(Partidas(4, Role.Mid, 3, Brand).Concat(Partidas(2, Role.Support, 2, Brand)));

        informe.StatsFor(new Segment(Role: Role.Mid, ChampionClass: ChampionClass.Mage))!.WinRate.Games.Should().Be(4);
        informe.StatsFor(new Segment(Role: Role.Support, ChampionClass: ChampionClass.Support))!.WinRate.Games.Should().Be(2);
        informe.StatsFor(new Segment(Role: Role.Support, ChampionClass: ChampionClass.Mage)).Should().BeNull();
    }

    [Fact]
    public void Agrupa_por_cola()
    {
        var informe = Segmentar(Partidas(3, Role.Mid, 3, cola: Queue.Solo).Concat(Partidas(5, Role.Mid, 1, cola: Queue.Flex)));

        informe.StatsFor(new Segment(Queue: Queue.Solo))!.NetWins.Should().Be(3);
        informe.StatsFor(new Segment(Queue: Queue.Flex))!.NetWins.Should().Be(-3);
    }

    [Fact]
    public void Agrupa_por_rol_principal_y_secundario()
    {
        var informe = Segmentar(Partidas(6, Role.Jungle, 4).Concat(Partidas(2, Role.Mid, 0)).Concat(Partidas(1, Role.Top, 1)));

        informe.RoleProfile.Principal.Should().Be(Role.Jungle);
        informe.StatsFor(new Segment(RoleKind: RoleKind.Principal))!.WinRate.Games.Should().Be(6);
        informe.StatsFor(new Segment(RoleKind: RoleKind.Secundario))!.WinRate.Games.Should().Be(3);
    }

    [Theory]
    [InlineData(14, false)]
    [InlineData(15, true)]
    public void Un_rol_tiene_muestra_suficiente_desde_15_partidas(int partidas, bool suficiente)
    {
        Segmentar(Partidas(partidas, Role.Mid, 7)).StatsFor(Segment.ForRole(Role.Mid))!.IsSampleSufficient.Should().Be(suficiente);
    }

    [Fact]
    public void Filtra_por_periodo_y_lo_registra_en_los_segmentos()
    {
        var periodo = new Period(MatchBuilder.FechaBase, MatchBuilder.FechaBase.AddHours(3));

        var informe = Segmentar(Partidas(10, Role.Mid, 10), periodo);

        informe.StatsFor(Segment.ForRole(Role.Mid, periodo))!.WinRate.Games.Should().Be(3);
        informe.StatsFor(Segment.ForRole(Role.Mid)).Should().BeNull();
    }

    [Fact]
    public void Ignora_las_partidas_donde_no_juega_la_cuenta()
    {
        var ajena = MatchBuilder.Nueva().ConCuenta(Role.Mid, ajuste: p => p.ConHash(
            LeagueOfKnowledge.Domain.Accounts.PuuidHash.From(new LeagueOfKnowledge.Domain.Accounts.Puuid(new string('q', 78))))).Build();

        Segmentar([ajena]).ValidGames.Should().Be(0);
    }

    [Fact]
    public void Las_victorias_netas_totales_son_victorias_menos_derrotas_de_las_partidas_validas()
    {
        var partidas = Partidas(9, Role.Jungle, 6).Concat(Partidas(7, Role.Mid, 2)).Concat(Partidas(4, Role.Bottom, 4, Jinx))
            .Append(MatchBuilder.Nueva().Remake().ConCuenta(Role.Mid, gana: true).Build()).ToList();

        var informe = Segmentar(partidas);
        var porRol = informe.Stats.Where(s => s.Segment is { Role: not null, ChampionClass: null }).ToList();

        porRol.Sum(s => s.NetWins).Should().Be((6 + 2 + 4) - (3 + 5 + 0));
        informe.NetWins.Should().Be(porRol.Sum(s => s.NetWins));
    }

    [Fact]
    public void Segmenta_las_partidas_reales_excluyendo_el_remake()
    {
        var informe = Segmenter.Segment(RiotFixtures.CargarTodas(), RiotFixtures.CuentaHash, (_, _) => null);

        informe.RemakesExcluded.Should().Be(1);
        informe.Unclassifiable.Should().Be(0);
        informe.ValidGames.Should().Be(7);
        informe.NetWins.Should().Be(3, "5 victorias y 2 derrotas en las partidas válidas");
        informe.StatsFor(Segment.ForRole(Role.Mid))!.WinRate.Games.Should().Be(3);
        informe.StatsFor(new Segment(Queue: Queue.Solo))!.WinRate.Games.Should().Be(1);
        informe.Stats.Should().OnlyContain(s => !s.IsSampleSufficient, "ningún segmento llega a 15 partidas");
    }
}
