using System.Reflection;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Domain.Insights;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Tests.Builders;
using LeagueOfKnowledge.Domain.Tests.Fixtures;

namespace LeagueOfKnowledge.Domain.Tests.Insights;

public class InsightEngineTests
{
    private static readonly DateTimeOffset Ahora = MatchBuilder.FechaBase.AddDays(2);

    private static IEnumerable<Match> Partidas(int cantidad, Role rol, int ganadas, Action<MatchBuilder>? ajuste = null,
        DateTimeOffset? desde = null) =>
        Enumerable.Range(0, cantidad).Select(i =>
        {
            var builder = MatchBuilder.Nueva()
                .Empezada((desde ?? MatchBuilder.FechaBase).AddHours(i))
                .ConCuenta(rol, gana: i < ganadas);
            ajuste?.Invoke(builder);
            return builder.Build();
        });

    private static SegmentationReport Informe(IEnumerable<Match> partidas) =>
        new Segmenter(SampleThresholds.Default).Segment(partidas, MatchBuilder.CuentaHash, (_, _) => null);

    private static IReadOnlyList<Insight> Generar(IEnumerable<Match> partidas, DateTimeOffset? ahora = null) =>
        InsightEngine.Generate(Informe(partidas), ahora ?? Ahora);

    private static void PeorQueElRival(MatchBuilder builder) => builder
        .ConCuenta(Role.Mid, ajuste: p => p
            .ConStats(s => s with { Deaths = 10, GoldEarned = 6000, VisionScore = 5, DamageToChampions = 5000, TotalMinionsKilled = 100 })
            .ConTimeline(t => t with { GoldAt15 = 3500, CsAt10 = 40 }));

    [Fact]
    public void R2_sin_muestra_suficiente_solo_hay_MuestraInsuficiente()
    {
        var insights = Generar(Partidas(10, Role.Mid, 8));

        var deMid = insights.Where(i => i.Segment == Segment.ForRole(Role.Mid)).ToList();
        deMid.Should().ContainSingle().Which.Type.Should().Be(InsightType.MuestraInsuficiente);
        deMid[0].Evidence.Games.Should().Be(10);
    }

    [Fact]
    public void R2_un_insight_de_Fortaleza_Ajuste_o_Pool_exige_muestra_suficiente()
    {
        var chica = Informe(Partidas(10, Role.Mid, 8)).StatsFor(Segment.ForRole(Role.Mid))!;

        foreach (var tipo in new[] { InsightType.Fortaleza, InsightType.Ajuste, InsightType.Pool })
        {
            var accion = () => new Insight(chica, tipo, 50, InsightEvidence.ForSegment(chica));
            accion.Should().Throw<DomainValidationException>().Which.Code.Should().Be("Insight.MuestraInsuficiente");
        }
    }

    [Fact]
    public void Un_rol_con_victorias_netas_positivas_y_muestra_suficiente_es_una_Fortaleza()
    {
        var insights = Generar(Partidas(18, Role.Jungle, 13));

        insights.Should().Contain(i => i.Type == InsightType.Fortaleza && i.Segment == Segment.ForRole(Role.Jungle)
            && i.Evidence.Metric == null && i.Evidence.WinRate!.NetWins == 8);
    }

    [Fact]
    public void Un_rol_claramente_perdedor_sugiere_jugarlo_menos()
    {
        var insights = Generar(Partidas(20, Role.Support, 4));

        insights.Should().ContainSingle(i => i.SuggestsAbandoning)
            .Which.Should().Match<Insight>(i => i.Type == InsightType.Ajuste && i.Segment == Segment.ForRole(Role.Support));
    }

    [Fact]
    public void R1_nunca_sugiere_abandonar_un_segmento_con_victorias_netas_positivas()
    {
        var insights = Generar(Partidas(16, Role.Mid, 9, PeorQueElRival));

        insights.Should().NotContain(i => i.SuggestsAbandoning);
        insights.Should().Contain(i => i.Type == InsightType.Ajuste, "se puede ajustar una métrica sin dejar el rol");
    }

    [Fact]
    public void R1_es_una_invariante_del_insight()
    {
        var positivo = Informe(Partidas(16, Role.Mid, 9)).StatsFor(Segment.ForRole(Role.Mid))!;

        var accion = () => new Insight(positivo, InsightType.Ajuste, 50, InsightEvidence.ForSegment(positivo), suggestsAbandoning: true);

        accion.Should().Throw<DomainValidationException>().Which.Code.Should().Be("Insight.R1");
    }

    [Fact]
    public void Una_metrica_donde_el_rival_te_supera_genera_un_Ajuste_con_evidencia()
    {
        var insights = Generar(Partidas(16, Role.Mid, 8,
            b => b.ConCuenta(Role.Mid, ajuste: p => p.ConStats(s => s with { GoldEarned = 6000 }))));

        var oro = insights.Single(i => i.Evidence.Metric == MetricId.GoldPerMin);
        oro.Type.Should().Be(InsightType.Ajuste);
        oro.SuggestsAbandoning.Should().BeFalse();
        oro.Evidence.OwnValue.Should().BeApproximately(200, 1e-9);
        oro.Evidence.OpponentValue.Should().BeApproximately(11000 / 30.0, 1e-9);
        oro.Evidence.PercentAhead.Should().Be(0);
        oro.Evidence.Games.Should().Be(16);
    }

    [Fact]
    public void Una_metrica_donde_superas_al_rival_es_una_Fortaleza()
    {
        var insights = Generar(Partidas(16, Role.Mid, 8, b => b.ConRival(r => r.ConStats(s => s with { VisionScore = 10 }))));

        insights.Should().Contain(i => i.Type == InsightType.Fortaleza && i.Evidence.Metric == MetricId.VisionPerMin);
    }

    [Fact]
    public void R3_como_maximo_3_Ajustes_por_rol()
    {
        var insights = Generar(Partidas(20, Role.Mid, 4, PeorQueElRival));

        insights.Count(i => i.Type == InsightType.Ajuste && i.Segment.Role == Role.Mid).Should().Be(3);
    }

    [Fact]
    public void R3_los_Ajustes_que_quedan_son_los_de_mayor_prioridad()
    {
        // Muertes (+150 %), visión (−80 %) y daño por minuto (−72 %) pesan más que oro (−14 %) y farmeo (−11 %).
        var insights = Generar(Partidas(20, Role.Mid, 10, b => b.ConCuenta(Role.Mid, ajuste: p => p.ConStats(s => s with
        {
            Deaths = 10, VisionScore = 5, DamageToChampions = 5000, GoldEarned = 9500, TotalMinionsKilled = 160,
        }))));

        insights.Where(i => i.Type == InsightType.Ajuste).Select(i => i.Evidence.Metric)
            .Should().BeEquivalentTo(new MetricId?[] { MetricId.DeathsPerMin, MetricId.VisionPerMin, MetricId.DamagePerMin });
    }

    [Fact]
    public void R3_la_prioridad_va_de_0_a_100_y_la_lista_sale_ordenada()
    {
        var insights = Generar(Partidas(20, Role.Mid, 4, PeorQueElRival).Concat(Partidas(18, Role.Jungle, 13)).Concat(Partidas(3, Role.Top, 1)));

        insights.Should().OnlyContain(i => i.Priority >= 0 && i.Priority <= 100);
        insights.Select(i => i.Priority).Should().BeInDescendingOrder();
    }

    [Fact]
    public void R3_un_segmento_que_pesa_mas_en_la_cuenta_tiene_mas_prioridad()
    {
        var insights = Generar(Partidas(30, Role.Jungle, 20).Concat(Partidas(15, Role.Top, 10)));

        var jungla = insights.Single(i => i.Type == InsightType.Fortaleza && i.Segment == Segment.ForRole(Role.Jungle));
        var top = insights.Single(i => i.Type == InsightType.Fortaleza && i.Segment == Segment.ForRole(Role.Top));
        jungla.Priority.Should().BeGreaterThan(top.Priority);
    }

    [Fact]
    public void R3_lo_reciente_tiene_mas_prioridad_que_lo_viejo()
    {
        var partidas = Partidas(18, Role.Jungle, 13).ToList();

        var reciente = Generar(partidas, MatchBuilder.FechaBase.AddDays(2)).Single(i => i.Type == InsightType.Fortaleza);
        var vieja = Generar(partidas, MatchBuilder.FechaBase.AddDays(200)).Single(i => i.Type == InsightType.Fortaleza);

        reciente.Priority.Should().BeGreaterThan(vieja.Priority);
    }

    [Fact]
    public void Ante_igual_prioridad_el_orden_es_determinista()
    {
        var partidas = Partidas(15, Role.Top, 10).Concat(Partidas(15, Role.Bottom, 10)).ToList();

        var primera = Generar(partidas).Select(i => (i.Segment, i.Type, i.Evidence.Metric)).ToList();
        var segunda = Generar(partidas.AsEnumerable().Reverse()).Select(i => (i.Segment, i.Type, i.Evidence.Metric)).ToList();

        segunda.Should().Equal(primera);
    }

    [Fact]
    public void R4_los_insights_no_tienen_datos_de_identidad_de_otros_jugadores()
    {
        Type[] identidad = [typeof(PuuidHash), typeof(Puuid), typeof(RiotId)];

        typeof(Insight).GetProperties().Concat(typeof(InsightEvidence).GetProperties())
            .Select(p => p.PropertyType)
            .Should().NotContain(t => identidad.Contains(t) || identidad.Contains(Nullable.GetUnderlyingType(t)));
        typeof(InsightEvidence).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Should().NotContain(p => p.PropertyType == typeof(ParticipantPerformance));
    }

    [Fact]
    public void Las_partidas_reales_no_alcanzan_muestra_y_solo_generan_MuestraInsuficiente()
    {
        var informe = new Segmenter(SampleThresholds.Default).Segment(RiotFixtures.CargarTodas(), RiotFixtures.CuentaHash, (_, _) => null);

        var insights = InsightEngine.Generate(informe, Ahora);

        insights.Should().NotBeEmpty().And.OnlyContain(i => i.Type == InsightType.MuestraInsuficiente);
    }
}
