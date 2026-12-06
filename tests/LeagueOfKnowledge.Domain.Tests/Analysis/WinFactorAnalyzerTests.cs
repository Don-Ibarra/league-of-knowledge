using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Domain.Insights;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Tests.Builders;

namespace LeagueOfKnowledge.Domain.Tests.Analysis;

public class WinFactorAnalyzerTests
{
    private static readonly Segment Mid = Segment.ForRole(Role.Mid);

    /// <summary>
    /// Partidas en mid donde el oro al 15 contra el rival (5200) depende del resultado: al ganar, +800 en promedio;
    /// al perder, −400. Las muertes varían igual en victorias y derrotas, así que no separan nada.
    /// </summary>
    private static List<AccountMatch> Partidas(int victorias, int derrotas, bool derrotasSinTimeline = false)
    {
        var partidas = new List<AccountMatch>();
        for (var i = 0; i < victorias + derrotas; i++)
        {
            var gana = i < victorias;
            var oro = (gana ? 6000 : 4800) + (i % 5 * 20) - 40;
            var partida = MatchBuilder.Nueva()
                .ConId($"LA2_{i + 1}")
                .Empezada(MatchBuilder.FechaBase.AddHours(i))
                .ConCuenta(Role.Mid, gana, p =>
                {
                    p.ConStats(s => s with { Deaths = 3 + (i % 3) }).ConTimeline(t => t with { GoldAt15 = oro });
                    if (!gana && derrotasSinTimeline)
                    {
                        p.SinTimeline();
                    }
                })
                .Build();
            partidas.Add(AccountMatch.Of(partida, MatchBuilder.CuentaHash)!);
        }

        return partidas;
    }

    [Fact]
    public void Sin_8_victorias_y_8_derrotas_no_calcula_factores()
    {
        var resultado = WinFactorAnalyzer.Analyze(Mid, Partidas(7, 20));

        resultado.IsSampleSufficient.Should().BeFalse();
        (resultado.Wins, resultado.Losses).Should().Be((7, 20));
        resultado.Factors.Should().BeEmpty();
    }

    [Fact]
    public void Ordena_las_metricas_por_tamano_de_efecto_y_marca_relevantes_las_de_d_mayor_o_igual_a_0_5()
    {
        var resultado = WinFactorAnalyzer.Analyze(Mid, Partidas(10, 10));

        resultado.IsSampleSufficient.Should().BeTrue();
        resultado.Factors.Select(f => Math.Abs(f.Effect.Value)).Should().BeInDescendingOrder();
        var oro = resultado.Factors[0];
        oro.Metric.Definition.Id.Should().Be(MetricId.GoldAt15);
        oro.IsLaneDiff.Should().BeTrue("las métricas de timeline se miden contra el rival de línea");
        oro.WinMean.Should().BeApproximately(800, 1);
        oro.LossMean.Should().BeApproximately(-400, 1);
        oro.IsRelevant.Should().BeTrue();
        resultado.Factors.Single(f => f.Metric.Definition.Id == MetricId.DeathsPerMin).IsRelevant.Should().BeFalse();
    }

    [Fact]
    public void Una_metrica_sin_8_valores_de_cada_lado_no_se_compara()
    {
        var resultado = WinFactorAnalyzer.Analyze(Mid, Partidas(10, 10, derrotasSinTimeline: true));

        resultado.IsSampleSufficient.Should().BeTrue();
        resultado.Factors.Should().NotContain(f => f.Metric.Definition.Id == MetricId.GoldAt15);
    }

    [Fact]
    public void Excluye_los_remakes()
    {
        var partidas = Partidas(8, 8);
        partidas.Add(AccountMatch.Of(
            MatchBuilder.Nueva().ConId("LA2_99").ConCuenta(Role.Mid, false).Remake().Build(), MatchBuilder.CuentaHash)!);

        var resultado = WinFactorAnalyzer.Analyze(Mid, partidas);

        (resultado.Wins, resultado.Losses).Should().Be((8, 8));
    }

    [Fact]
    public void Exige_un_segmento_con_rol()
    {
        var accion = () => WinFactorAnalyzer.Analyze(new Segment(Queue: Queue.Flex), Partidas(8, 8));

        accion.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Explica_lo_que_mas_separa_tus_victorias_de_tus_derrotas()
    {
        var texto = WinFactorTextRenderer.Render(WinFactorAnalyzer.Analyze(Mid, Partidas(10, 10)));

        texto.Should().Be(
            "En mid, cuando ganás sacás +800 de oro al minuto 15 sobre tu rival; cuando perdés, −400. " +
            "Es lo que más separa tus victorias de tus derrotas.");
    }

    [Fact]
    public void Sin_muestra_lo_dice_sin_inventar_factores()
    {
        var texto = WinFactorTextRenderer.Render(WinFactorAnalyzer.Analyze(Mid, Partidas(7, 20)));

        texto.Should().Be("En mid tenés 7 victorias y 20 derrotas: hacen falta al menos 8 de cada una para ver qué las separa.");
    }
}
