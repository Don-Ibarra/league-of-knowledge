using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Insights;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Tests.Builders;

namespace LeagueOfKnowledge.Domain.Tests.Analysis;

public class MatchupAnalyzerTests
{
    private const int Ahri = 103;
    private const int Lux = 99;
    private const int Syndra = 134;

    // Rivales: 1xx magos, 2xx asesinos, 3xx tanques; 999 no está en el catálogo.
    private const int RivalMago = 101;
    private const int RivalAsesino = 201;
    private const int RivalTanque = 301;
    private const int RivalDesconocido = 999;

    private static readonly DateTimeOffset Ahora = MatchBuilder.FechaBase.AddDays(60);

    private static ChampionClass? ClaseDe(int campeon, Role rol) => campeon switch
    {
        >= 100 and < 200 => ChampionClass.Mage,
        >= 200 and < 300 => ChampionClass.Assassin,
        >= 300 and < 400 => ChampionClass.Tank,
        _ => null,
    };

    private sealed class Historial
    {
        private readonly List<AccountMatch> _partidas = [];

        public IReadOnlyList<AccountMatch> Partidas => _partidas;

        /// <summary>Partidas en mid con <paramref name="campeon"/> contra <paramref name="rival"/>; "G" gana y "P" pierde.</summary>
        public Historial Contra(int rival, int campeon, string resultados, int oroAl15 = 5200, bool sinRival = false)
        {
            foreach (var resultado in resultados)
            {
                var builder = MatchBuilder.Nueva()
                    .ConId($"LA2_{_partidas.Count + 1}")
                    .Empezada(MatchBuilder.FechaBase.AddHours(_partidas.Count))
                    .ConCuenta(Role.Mid, resultado == 'G', p => p.ConCampeon(campeon).ConTimeline(t => t with { GoldAt15 = oroAl15 }))
                    .ConRival(p => p.ConCampeon(rival));
                if (sinRival)
                {
                    // Dos rivales en mid: no hay rival de línea único (ADR-006).
                    builder.ConParticipante(6, p => p.ConRol(Role.Mid).ConCampeon(rival));
                }

                _partidas.Add(AccountMatch.Of(builder.Build(), MatchBuilder.CuentaHash)!);
            }

            return this;
        }
    }

    private static string Veces(char resultado, int cantidad) => new(resultado, cantidad);

    private static MatchupReport Analizar(Historial historial) =>
        MatchupAnalyzer.Analyze(Role.Mid, historial.Partidas, ClaseDe, Ahora);

    [Fact]
    public void Agrupa_winrate_y_LaneDiff_por_clase_del_rival_de_linea()
    {
        var historial = new Historial()
            .Contra(RivalMago, Ahri, "GGGP", oroAl15: 5700)
            .Contra(RivalAsesino, Ahri, "PP", oroAl15: 4900);

        var informe = Analizar(historial);

        informe.ByOpponentClass.Select(c => c.OpponentClass).Should().Equal(ChampionClass.Mage, ChampionClass.Assassin);
        var magos = informe.ByOpponentClass[0];
        (magos.WinRate.Games, magos.WinRate.Wins).Should().Be((4, 3));
        magos.GoldAt15LaneDiff.Should().BeApproximately(500, 0.001);
        informe.ByOpponentClass[1].GoldAt15LaneDiff.Should().BeApproximately(-300, 0.001);
    }

    [Fact]
    public void Sin_rival_unico_o_con_clase_desconocida_la_partida_no_entra_y_se_informa()
    {
        var historial = new Historial()
            .Contra(RivalMago, Ahri, "GG")
            .Contra(RivalDesconocido, Ahri, "G")
            .Contra(RivalMago, Ahri, "P", sinRival: true);

        var informe = Analizar(historial);

        informe.ByOpponentClass.Should().ContainSingle().Which.WinRate.Games.Should().Be(2);
        informe.GamesWithoutOpponentClass.Should().Be(2);
    }

    [Fact]
    public void Un_campeon_que_gana_la_mitad_o_mas_contra_cada_clase_es_seguro_para_elegir_temprano()
    {
        var historial = new Historial()
            .Contra(RivalMago, Ahri, "GGGP")
            .Contra(RivalAsesino, Ahri, "GGP")
            .Contra(RivalTanque, Ahri, "GGP");

        var ahri = Analizar(historial).Champions.Single(c => c.ChampionId == Ahri);

        ahri.Profile.Should().Be(MatchupProfile.Seguro);
        ahri.ByOpponentClass.Should().HaveCount(3);
    }

    [Fact]
    public void Un_campeon_que_gana_contra_unas_clases_y_pierde_contra_otras_depende_del_matchup()
    {
        var historial = new Historial()
            .Contra(RivalMago, Lux, "GGGGG")
            .Contra(RivalTanque, Lux, "PPPPG");

        var lux = Analizar(historial).Champions.Single(c => c.ChampionId == Lux);

        lux.Profile.Should().Be(MatchupProfile.DependeDelMatchup);
    }

    [Fact]
    public void Sin_10_partidas_o_sin_dos_clases_con_3_partidas_no_hay_evidencia()
    {
        var historial = new Historial()
            .Contra(RivalMago, Ahri, "GGGGGGGGG")
            .Contra(RivalMago, Syndra, Veces('G', 12))
            .Contra(RivalAsesino, Syndra, "GG");

        var campeones = Analizar(historial).Champions.ToDictionary(c => c.ChampionId);

        campeones[Ahri].Profile.Should().Be(MatchupProfile.SinEvidencia, "tiene 9 partidas");
        campeones[Syndra].Profile.Should().Be(MatchupProfile.SinEvidencia, "solo enfrentó magos 3 veces o más");
    }

    [Fact]
    public void Genera_insights_de_Matchup_solo_para_clases_rivales_con_muestra_suficiente()
    {
        var historial = new Historial()
            .Contra(RivalTanque, Ahri, "G" + Veces('P', 15))
            .Contra(RivalMago, Ahri, Veces('G', 14));

        var insights = Analizar(historial).Insights.Where(i => i.Segment.OpponentClass is not null).ToList();

        var tanques = insights.Should().ContainSingle().Subject;
        tanques.Type.Should().Be(InsightType.Matchup);
        tanques.Segment.Should().Be(new Segment(Role: Role.Mid, OpponentClass: ChampionClass.Tank));
        tanques.SuggestsAbandoning.Should().BeFalse();
    }

    [Fact]
    public void Genera_insights_de_Matchup_para_campeones_seguros_y_dependientes_sin_sugerir_abandonar()
    {
        var historial = new Historial()
            .Contra(RivalMago, Ahri, "GGGP").Contra(RivalAsesino, Ahri, "GGP").Contra(RivalTanque, Ahri, "GGP")
            .Contra(RivalMago, Lux, "GGGGG").Contra(RivalTanque, Lux, "PPPPG");
        string? Nombre(int id) => id switch { Ahri => "Ahri", Lux => "Lux", _ => null };

        var porCampeon = Analizar(historial).Insights
            .Where(i => i.Segment.ChampionId is not null)
            .ToDictionary(i => i.Segment.ChampionId!.Value, i => InsightTextRenderer.Render(i, Nombre));

        porCampeon[Ahri].Should().Be(
            "Con Ahri en mid ganás la mitad o más contra todas las clases que enfrentaste seguido (10 partidas): " +
            "es una opción segura para elegir temprano.");
        porCampeon[Lux].Should().Be(
            "Con Lux en mid el resultado depende del matchup: winrate 100 % contra magos y 20 % contra tanques. " +
            "Elegilo cuando ya sepas contra quién jugás.");
        Analizar(historial).Insights.Should().OnlyContain(i => i.Type == InsightType.Matchup && !i.SuggestsAbandoning);
    }

    [Fact]
    public void El_texto_por_clase_rival_habla_de_la_clase_y_no_de_otros_jugadores()
    {
        var historial = new Historial().Contra(RivalTanque, Ahri, "G" + Veces('P', 15));

        var texto = InsightTextRenderer.Render(Analizar(historial).Insights.Single(i => i.Segment.OpponentClass is not null));

        texto.Should().Be(
            "Contra tanques en mid llevás −14 victorias netas en 16 partidas (winrate 6,3 %, como mucho 28,3 % con 95 % de confianza). " +
            "Es un tipo de rival que te cuesta: preparalo antes de la partida.");
    }
}
