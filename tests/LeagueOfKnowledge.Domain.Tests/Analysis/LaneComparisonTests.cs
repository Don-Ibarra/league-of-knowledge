using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Tests.Builders;
using LeagueOfKnowledge.Domain.Tests.Fixtures;

namespace LeagueOfKnowledge.Domain.Tests.Analysis;

public class LaneComparisonTests
{
    private static readonly RoleMetric OroAl15 = MetricCatalog.ForRole(Role.Mid).Single(m => m.Definition.Id == MetricId.GoldAt15);
    private static readonly RoleMetric MuertesPorMinuto = MetricCatalog.ForRole(Role.Mid).Single(m => m.Definition.Id == MetricId.DeathsPerMin);

    private static AccountMatch ConOroAl15(int propio, int rival) => AccountMatch.Of(
        MatchBuilder.Nueva()
            .ConCuenta(Role.Mid, ajuste: p => p.ConTimeline(t => t with { GoldAt15 = propio }))
            .ConRival(r => r.ConTimeline(t => t with { GoldAt15 = rival }))
            .Build(),
        MatchBuilder.CuentaHash)!;

    [Fact]
    public void Calcula_el_LaneDiff_de_cada_partida()
    {
        var diferencias = LaneComparison.Diffs([ConOroAl15(5300, 5000)], OroAl15.Definition);

        diferencias.Should().ContainSingle().Which.Diff.Should().Be(300);
    }

    [Fact]
    public void Calcula_media_mediana_y_porcentaje_de_partidas_superando_al_rival()
    {
        var partidas = new[] { ConOroAl15(5100, 5000), ConOroAl15(4950, 5000), ConOroAl15(5300, 5000) };

        var resultado = LaneComparison.Compare(partidas, OroAl15)!;

        resultado.Games.Should().Be(3);
        resultado.MeanDiff.Should().BeApproximately(350.0 / 3, 1e-9);
        resultado.MedianDiff.Should().Be(100);
        resultado.PercentAhead.Should().BeApproximately(2.0 / 3, 1e-9);
        resultado.OwnMean.Should().BeApproximately(15350.0 / 3, 1e-9);
        resultado.OpponentMean.Should().Be(5000);
    }

    [Fact]
    public void Con_cantidad_par_la_mediana_es_el_promedio_de_los_dos_centrales()
    {
        var partidas = new[] { ConOroAl15(5100, 5000), ConOroAl15(5300, 5000), ConOroAl15(4900, 5000), ConOroAl15(5000, 5000) };

        LaneComparison.Compare(partidas, OroAl15)!.MedianDiff.Should().Be(50);
    }

    [Fact]
    public void En_metricas_donde_menos_es_mejor_superar_al_rival_es_tener_menos()
    {
        var partida = AccountMatch.Of(MatchBuilder.Nueva()
            .ConCuenta(Role.Mid, ajuste: p => p.ConStats(s => s with { Deaths = 2 }))
            .ConRival(r => r.ConStats(s => s with { Deaths = 8 }))
            .Build(), MatchBuilder.CuentaHash)!;

        var resultado = LaneComparison.Compare([partida], MuertesPorMinuto)!;

        resultado.MeanDiff.Should().BeNegative();
        resultado.PercentAhead.Should().Be(1);
    }

    [Fact]
    public void No_imputa_ceros_cuando_falta_la_timeline()
    {
        var sinTimeline = AccountMatch.Of(MatchBuilder.Nueva().SinTimeline().Build(), MatchBuilder.CuentaHash)!;

        var resultado = LaneComparison.Compare([ConOroAl15(5200, 5000), sinTimeline], OroAl15)!;

        resultado.Games.Should().Be(1);
        resultado.MeanDiff.Should().Be(200);
    }

    [Fact]
    public void Ignora_las_partidas_sin_rival_de_linea_unico()
    {
        var sinRival = AccountMatch.Of(MatchBuilder.Nueva().ConCuenta(Role.Mid).ConRival(r => r.ConRol(Role.Top)).Build(),
            MatchBuilder.CuentaHash)!;

        LaneComparison.Compare([ConOroAl15(5200, 5000), sinRival], OroAl15)!.Games.Should().Be(1);
    }

    [Fact]
    public void Sin_partidas_comparables_no_hay_resultado()
    {
        LaneComparison.Compare([], OroAl15).Should().BeNull();
    }

    [Fact]
    public void Un_empate_no_cuenta_como_superar_al_rival()
    {
        LaneComparison.Compare([ConOroAl15(5000, 5000)], OroAl15)!.PercentAhead.Should().Be(0);
    }

    [Fact]
    public void Compara_las_partidas_reales_de_mid_contra_su_rival()
    {
        var mid = RiotFixtures.CargarTodas()
            .Select(p => AccountMatch.Of(p, RiotFixtures.CuentaHash)!)
            .Where(p => !p.Match.IsRemake && p.Role == Role.Mid)
            .ToList();

        var resultado = LaneComparison.Compare(mid, OroAl15)!;

        resultado.Games.Should().Be(3);
        resultado.OwnMean.Should().BeGreaterThan(3000);
        resultado.OpponentMean.Should().BeGreaterThan(3000);
    }
}
