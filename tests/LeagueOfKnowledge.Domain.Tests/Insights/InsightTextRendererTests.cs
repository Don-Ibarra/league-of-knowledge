using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Insights;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Tests.Builders;

namespace LeagueOfKnowledge.Domain.Tests.Insights;

public class InsightTextRendererTests
{
    private static SegmentStats Stats(Segment segmento, int victorias, int partidas) =>
        new(segmento, new WinRate(victorias, partidas), RequiredGames: 15);

    [Fact]
    public void Fortaleza_de_segmento()
    {
        var stats = Stats(Segment.ForRole(Role.Jungle), 13, 18);

        var texto = InsightTextRenderer.Render(new Insight(stats, InsightType.Fortaleza, 70, InsightEvidence.ForSegment(stats)));

        texto.Should().Be("En jungla llevás +8 victorias netas en 18 partidas (13 ganadas, 5 perdidas; winrate 72,2 %). Es un punto fuerte: seguí por ahí.");
    }

    [Fact]
    public void Ajuste_que_sugiere_jugar_menos_un_segmento()
    {
        var stats = Stats(new Segment(Role: Role.Bottom, ChampionClass: ChampionClass.Mage), 4, 20);

        var texto = InsightTextRenderer.Render(new Insight(stats, InsightType.Ajuste, 80, InsightEvidence.ForSegment(stats), suggestsAbandoning: true));

        texto.Should().StartWith("Con magos en bot llevás −12 victorias netas en 20 partidas (winrate 20 %, como mucho ");
        texto.Should().EndWith(" con 95 % de confianza). Considerá jugarlo menos mientras ajustás lo demás.");
    }

    [Fact]
    public void Ajuste_de_metrica_contra_el_rival_de_linea()
    {
        var stats = Stats(Segment.ForRole(Role.Mid), 8, 16);
        var evidencia = new InsightEvidence(16, stats.WinRate, MetricId.GoldAt15, OwnValue: 4810.4, OpponentValue: 5230, PercentAhead: 0.25);

        var texto = InsightTextRenderer.Render(new Insight(stats, InsightType.Ajuste, 60, evidencia));

        texto.Should().Be("En mid, en oro al minuto 15 tu rival de línea te saca ventaja: promediás 4810,4 contra 5230 y lo superás en el 25 % de 16 partidas. Es lo primero para trabajar.");
    }

    [Fact]
    public void Fortaleza_de_metrica_en_porcentajes()
    {
        var stats = Stats(Segment.ForRole(Role.Support), 10, 16);
        var evidencia = new InsightEvidence(16, stats.WinRate, MetricId.KillParticipation, OwnValue: 0.62, OpponentValue: 0.51, PercentAhead: 0.75);

        var texto = InsightTextRenderer.Render(new Insight(stats, InsightType.Fortaleza, 40, evidencia));

        texto.Should().Be("En soporte le ganás a tu rival de línea en participación en kills: 62 % contra 51 %, mejor en el 75 % de 16 partidas.");
    }

    [Fact]
    public void Muestra_insuficiente_dice_cuantas_partidas_faltan()
    {
        var stats = Stats(new Segment(Queue: Queue.Solo), 1, 1);

        var texto = InsightTextRenderer.Render(new Insight(stats, InsightType.MuestraInsuficiente, 5, InsightEvidence.ForSegment(stats)));

        texto.Should().Be("En Solo/Duo tenés 1 partida: hacen falta 15 para sacar conclusiones.");
    }

    [Fact]
    public void Describe_segmentos_por_periodo_y_por_tipo_de_rol()
    {
        var periodo = new Period(new DateTimeOffset(2026, 8, 12, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero));

        InsightTextRenderer.Describe(Segment.ForRole(Role.Top, periodo)).Should().Be("en top (del 12/08/2026 al 31/08/2026)");
        InsightTextRenderer.Describe(new Segment(RoleKind: RoleKind.Secundario)).Should().Be("en tus roles secundarios");
        InsightTextRenderer.Describe(new Segment(Queue: Queue.Flex)).Should().Be("en Flex");
    }

    [Fact]
    public void R1_y_R4_ningun_texto_culpa_a_otros_ni_sugiere_abandonar_lo_que_funciona()
    {
        var partidas = Enumerable.Range(0, 20).Select(i => MatchBuilder.Nueva()
            .Empezada(MatchBuilder.FechaBase.AddHours(i))
            .ConCuenta(Role.Mid, gana: i < 12, ajuste: p => p.ConStats(s => s with { Deaths = 10, GoldEarned = 6000 }))
            .Build());
        var informe = new Segmenter(SampleThresholds.Default).Segment(partidas, MatchBuilder.CuentaHash, (_, _) => null);

        var textos = InsightEngine.Generate(informe, MatchBuilder.FechaBase).Select(InsightTextRenderer.Render).ToList();

        textos.Should().NotBeEmpty();
        textos.Should().OnlyContain(t => !t.Contains("compañer", StringComparison.OrdinalIgnoreCase)
            && !t.Contains("culpa", StringComparison.OrdinalIgnoreCase)
            && !t.Contains("tu equipo", StringComparison.OrdinalIgnoreCase)
            && !t.Contains("jugarlo menos", StringComparison.OrdinalIgnoreCase));
    }
}
