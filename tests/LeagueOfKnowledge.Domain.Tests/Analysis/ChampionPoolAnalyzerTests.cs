using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Insights;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Tests.Builders;

namespace LeagueOfKnowledge.Domain.Tests.Analysis;

public class ChampionPoolAnalyzerTests
{
    private const int Brand = 63;
    private const int Zyra = 143;
    private const int Lux = 99;
    private const int Nami = 267;

    private static readonly DateTimeOffset Ahora = MatchBuilder.FechaBase.AddDays(60);

    /// <summary>Partidas de soporte con un campeón, en orden cronológico; "G" gana y "P" pierde.</summary>
    private sealed class Historial
    {
        private readonly List<AccountMatch> _partidas = [];

        public IReadOnlyList<AccountMatch> Partidas => _partidas;

        public Historial Con(int campeon, string resultados, Role rol = Role.Support, int? oroAl15 = null)
        {
            foreach (var resultado in resultados)
            {
                var partida = MatchBuilder.Nueva()
                    .ConId($"LA2_{_partidas.Count + 1}")
                    .Empezada(MatchBuilder.FechaBase.AddHours(_partidas.Count))
                    .ConCuenta(rol, resultado == 'G', p =>
                    {
                        p.ConCampeon(campeon);
                        if (oroAl15 is { } oro)
                        {
                            p.ConTimeline(t => t with { GoldAt15 = oro });
                        }
                    })
                    .Build();
                _partidas.Add(AccountMatch.Of(partida, MatchBuilder.CuentaHash)!);
            }

            return this;
        }

        public Historial Remake(int campeon)
        {
            var remake = MatchBuilder.Nueva().ConId($"LA2_9{_partidas.Count}").ConCuenta(Role.Support, false, p => p.ConCampeon(campeon)).Remake().Build();
            _partidas.Add(AccountMatch.Of(remake, MatchBuilder.CuentaHash)!);
            return this;
        }
    }

    private static string Veces(char resultado, int cantidad) => new(resultado, cantidad);

    private static ChampionPool Analizar(Historial historial, Role rol = Role.Support) =>
        ChampionPoolAnalyzer.Analyze(rol, historial.Partidas, Ahora);

    private static ChampionPoolEntry Entrada(ChampionPool pool, int campeon) => pool.Champions.Single(c => c.ChampionId == campeon);

    [Fact]
    public void Calcula_N_winrate_con_Wilson_victorias_netas_y_LaneDiff_de_oro_al_15_por_campeon()
    {
        var historial = new Historial().Con(Brand, "GGGP", oroAl15: 5600).Remake(Brand);

        var brand = Entrada(Analizar(historial), Brand);

        (brand.WinRate.Games, brand.WinRate.Wins, brand.NetWins).Should().Be((4, 3, 2));
        brand.WinRate.WilsonLower.Should().BeLessThan(brand.WinRate.Value);
        brand.GoldAt15LaneDiff.Should().BeApproximately(400, 0.001, "el rival llega al 15 con 5200");
        brand.LaneDiffGames.Should().Be(4);
    }

    [Fact]
    public void Solo_mira_el_rol_pedido_y_ordena_por_partidas()
    {
        var historial = new Historial().Con(Brand, "GP").Con(Zyra, "GPG").Con(Lux, "GGGG", Role.Mid);

        var pool = Analizar(historial);

        pool.Champions.Select(c => c.ChampionId).Should().Equal(Zyra, Brand);
    }

    [Fact]
    public void Clasifica_Fuerte_si_el_limite_inferior_de_Wilson_supera_50()
    {
        var brand = Entrada(Analizar(new Historial().Con(Brand, Veces('G', 11) + "P")), Brand);

        brand.WinRate.WilsonLower.Should().BeGreaterThan(0.5);
        brand.Tier.Should().Be(ChampionTier.Fuerte);
    }

    [Fact]
    public void Clasifica_Debil_si_el_limite_superior_de_Wilson_no_llega_a_50()
    {
        Entrada(Analizar(new Historial().Con(Brand, "G" + Veces('P', 11))), Brand).Tier.Should().Be(ChampionTier.Debil);
    }

    [Fact]
    public void Clasifica_Neutral_si_con_10_partidas_o_mas_el_intervalo_cruza_50()
    {
        Entrada(Analizar(new Historial().Con(Brand, "GPGPGPGPGPGP")), Brand).Tier.Should().Be(ChampionTier.Neutral);
    }

    [Fact]
    public void Con_menos_de_10_partidas_no_hay_evidencia_aunque_gane_todas()
    {
        var brand = Entrada(Analizar(new Historial().Con(Brand, Veces('G', 9))), Brand);

        brand.WinRate.WilsonLower.Should().BeGreaterThan(0.5);
        brand.Tier.Should().Be(ChampionTier.SinEvidencia);
    }

    [Fact]
    public void La_tendencia_compara_las_ultimas_10_con_las_primeras_10_desde_20_partidas()
    {
        var conTendencia = Entrada(Analizar(new Historial().Con(Brand, "PPPPPPPPGG" + "GPGP" + "GGGGGGGGPP")), Brand);
        var sinTendencia = Entrada(Analizar(new Historial().Con(Brand, Veces('G', 19))), Brand);

        conTendencia.Trend.Should().NotBeNull();
        conTendencia.Trend!.Earlier.Value.Should().BeApproximately(0.2, 1e-9);
        conTendencia.Trend.Recent.Value.Should().BeApproximately(0.8, 1e-9);
        sinTendencia.Trend.Should().BeNull();
    }

    [Fact]
    public void Genera_insights_de_Pool_para_campeones_fuertes_y_debiles()
    {
        var pool = Analizar(new Historial().Con(Brand, Veces('G', 11) + "P").Con(Zyra, "G" + Veces('P', 11)));

        var brand = pool.Insights.Single(i => i.Segment.ChampionId == Brand);
        var zyra = pool.Insights.Single(i => i.Segment.ChampionId == Zyra);
        (brand.Type, brand.SuggestsAbandoning).Should().Be((InsightType.Pool, false));
        (zyra.Type, zyra.SuggestsAbandoning).Should().Be((InsightType.Pool, true));
        brand.Segment.Should().Be(new Segment(Role: Role.Support, ChampionId: Brand));
        brand.Context.RequiredGames.Should().Be(10);
    }

    [Fact]
    public void R2_sin_evidencia_ni_neutrales_no_generan_insights_de_Pool()
    {
        var pool = Analizar(new Historial().Con(Brand, Veces('G', 9)).Con(Zyra, "GPGPGPGPGPGP"));

        pool.Insights.Should().NotContain(i => i.Type == InsightType.Pool);
    }

    [Fact]
    public void Genera_un_insight_de_Tendencia_cuando_el_winrate_cambia_20_puntos_o_mas()
    {
        var pool = Analizar(new Historial().Con(Brand, "PPPPPPPPGG" + "GPGP" + "GGGGGGGGPP"));

        var tendencia = pool.Insights.Single(i => i.Type == InsightType.Tendencia);
        (tendencia.Evidence.EarlierWinRate, tendencia.Evidence.RecentWinRate).Should().Be((0.2, 0.8));
    }

    [Fact]
    public void R1_una_tendencia_a_la_baja_no_sugiere_abandonar_un_campeon_con_victorias_netas_positivas()
    {
        var pool = Analizar(new Historial().Con(Nami, "GGGGGGGGGG" + "GGGG" + "GGGPPPPPPP"));

        Entrada(pool, Nami).NetWins.Should().BePositive();
        pool.Insights.Should().Contain(i => i.Type == InsightType.Tendencia);
        pool.Insights.Should().NotContain(i => i.SuggestsAbandoning);
    }

    [Fact]
    public void R1_es_invariante_tambien_para_los_insights_de_Pool()
    {
        var stats = new SegmentStats(new Segment(Role: Role.Support, ChampionId: Brand), new WinRate(8, 12), 10);

        var accion = () => new Insight(stats, InsightType.Pool, 50, InsightEvidence.ForSegment(stats), suggestsAbandoning: true);

        accion.Should().Throw<LeagueOfKnowledge.Domain.Common.DomainValidationException>().Which.Code.Should().Be("Insight.R1");
    }

    [Fact]
    public void Los_textos_nombran_al_campeon_y_respetan_R1()
    {
        var pool = Analizar(new Historial()
            .Con(Brand, Veces('G', 11) + "P")
            .Con(Zyra, "G" + Veces('P', 11))
            .Con(Nami, "PPPPPPPPGG" + "GPGP" + "GGGGGGGGPP"));
        string? Nombre(int id) => id switch { Brand => "Brand", Zyra => "Zyra", Nami => "Nami", _ => null };

        var textos = pool.Insights.ToDictionary(i => (i.Type, i.Segment.ChampionId), i => InsightTextRenderer.Render(i, Nombre));

        textos[(InsightType.Pool, Brand)].Should().Be(
            "Con Brand en soporte llevás +10 victorias netas en 12 partidas (winrate 91,7 %, al menos 64,6 % con 95 % de confianza). " +
            "Es un campeón fuerte de tu pool.");
        textos[(InsightType.Pool, Zyra)].Should().StartWith("Con Zyra en soporte llevás −10 victorias netas en 12 partidas")
            .And.EndWith("Considerá dejarlo en pausa mientras afinás el resto del pool.");
        textos[(InsightType.Tendencia, Nami)].Should().Be(
            "Con Nami en soporte tus últimas 10 partidas tienen winrate 80 %, contra 20 % de las primeras 10. Viene en subida.");
        InsightTextRenderer.Describe(new Segment(Role: Role.Support, ChampionId: Lux), Nombre).Should().Be("con el campeón 99 en soporte");
    }
}
