using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Domain.Insights;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Tests.Builders;

namespace LeagueOfKnowledge.Domain.Tests.Analysis;

public class BreakPointDetectorTests
{
    private const int Brand = 63;
    private const int Zyra = 143;
    private const int LeeSin = 64;

    private static ChampionClass? ClaseDe(int campeon, Role rol) => (campeon, rol) switch
    {
        (Brand or Zyra, Role.Support) => ChampionClass.Support,
        (LeeSin, _) => ChampionClass.Fighter,
        _ => ChampionClass.Mage,
    };

    /// <summary>
    /// Arma partidas consecutivas a partir de un patrón de resultados ("G" gana, "P" pierde) que se repite
    /// hasta completar <paramref name="cantidad"/>, todas en el mismo rol y campeón.
    /// </summary>
    private sealed class Historial
    {
        private readonly List<AccountMatch> _partidas = [];

        public IReadOnlyList<AccountMatch> Partidas => _partidas;

        public Historial Tramo(int cantidad, string patron, Role rol = Role.Mid, int campeon = 1, int muertes = 4)
        {
            for (var i = 0; i < cantidad; i++)
            {
                var gana = patron[i % patron.Length] == 'G';
                var partida = MatchBuilder.Nueva()
                    .ConId($"LA2_{_partidas.Count + 1}")
                    .Empezada(MatchBuilder.FechaBase.AddHours(_partidas.Count * 6))
                    .ConCuenta(rol, gana, p => p.ConCampeon(campeon).ConStats(s => s with { Deaths = muertes }))
                    .Build();
                _partidas.Add(AccountMatch.Of(partida, MatchBuilder.CuentaHash)!);
            }

            return this;
        }

        public Historial Remakes(int cantidad)
        {
            for (var i = 0; i < cantidad; i++)
            {
                var remake = MatchBuilder.Nueva()
                    .ConId($"LA2_9{i}")
                    .Empezada(MatchBuilder.FechaBase.AddHours(_partidas.Count * 6 + 1))
                    .ConCuenta(Role.Mid, false)
                    .Remake()
                    .Build();
                _partidas.Add(AccountMatch.Of(remake, MatchBuilder.CuentaHash)!);
            }

            return this;
        }
    }

    private static IReadOnlyList<BreakPoint> Detectar(Historial historial, BreakPointSettings? ajustes = null) =>
        BreakPointDetector.Detect(historial.Partidas, ClaseDe, ajustes);

    [Fact]
    public void Con_menos_de_60_partidas_validas_no_devuelve_puntos()
    {
        var historial = new Historial().Tramo(30, "P").Tramo(29, "G").Remakes(5);

        Detectar(historial).Should().BeEmpty();
    }

    [Fact]
    public void Detecta_el_cambio_de_una_mala_racha_a_una_buena()
    {
        var historial = new Historial().Tramo(40, "PPG").Tramo(40, "GGP");

        var punto = Detectar(historial).Should().ContainSingle().Subject;

        punto.GameIndex.Should().BeInRange(38, 42);
        punto.Comparison.NetPerGameBefore.Should().BeNegative();
        punto.Comparison.NetPerGameAfter.Should().BePositive();
        punto.MatchId.Should().Be(historial.Partidas[punto.GameIndex].Match.Id);
    }

    [Fact]
    public void Una_curva_pareja_no_tiene_puntos_de_quiebre()
    {
        Detectar(new Historial().Tramo(120, "GP")).Should().BeEmpty();
    }

    [Fact]
    public void Una_racha_larga_no_genera_dos_puntos_a_menos_de_la_distancia_minima()
    {
        var historial = new Historial().Tramo(40, "GP").Tramo(20, "G").Tramo(40, "GP");

        var puntos = Detectar(historial);
        var sinDistancia = Detectar(historial, BreakPointSettings.Default with { MinDistance = 1 });

        puntos.Should().Contain(p => p.GameIndex >= 38 && p.GameIndex <= 42, "la racha empieza en la partida 40");
        puntos.Zip(puntos.Skip(1), (a, b) => b.GameIndex - a.GameIndex).Should().OnlyContain(d => d >= 25);
        sinDistancia.Zip(sinDistancia.Skip(1), (a, b) => b.GameIndex - a.GameIndex)
            .Should().Contain(d => d < 25, "sin distancia mínima la misma racha ocupa varios cupos seguidos");
    }

    [Fact]
    public void Devuelve_como_maximo_tres_puntos_separados_y_en_orden_cronologico()
    {
        var historial = new Historial().Tramo(40, "PPG").Tramo(40, "GGP").Tramo(40, "PPG").Tramo(40, "GGP").Tramo(40, "PPG");

        var puntos = Detectar(historial);

        puntos.Should().HaveCount(3);
        puntos.Select(p => p.GameIndex).Should().BeInAscendingOrder();
        puntos.Zip(puntos.Skip(1), (a, b) => b.GameIndex - a.GameIndex).Should().OnlyContain(d => d >= 25);
    }

    [Fact]
    public void La_distancia_minima_y_el_maximo_son_configurables()
    {
        var historial = new Historial().Tramo(40, "GP").Tramo(20, "G").Tramo(40, "GP");

        var puntos = Detectar(historial, BreakPointSettings.Default with { MinDistance = 15 });

        puntos.Should().HaveCountGreaterThanOrEqualTo(2);
        Detectar(historial, BreakPointSettings.Default with { MinDistance = 15, MaxPoints = 1 }).Should().ContainSingle();
    }

    [Fact]
    public void Compara_las_30_partidas_previas_con_las_30_posteriores()
    {
        var historial = new Historial()
            .Tramo(40, "P", Role.Jungle, LeeSin, muertes: 8)
            .Tramo(20, "G", Role.Support, Brand, muertes: 2)
            .Tramo(20, "G", Role.Support, Zyra, muertes: 2);

        var comparacion = Detectar(historial).Should().ContainSingle().Subject.Comparison;

        (comparacion.GamesBefore, comparacion.GamesAfter).Should().Be((30, 30));
        comparacion.Roles.Should().ContainEquivalentOf(new ShareChange<Role>(Role.Jungle, 1, 0))
            .And.ContainEquivalentOf(new ShareChange<Role>(Role.Support, 0, 1));
        comparacion.Classes.Should().ContainEquivalentOf(new ShareChange<ChampionClass>(ChampionClass.Support, 0, 1));
        comparacion.ChampionsStarted.Select(c => c.ChampionId).Should().BeEquivalentTo([Brand, Zyra]);
        comparacion.ChampionsDropped.Select(c => c.ChampionId).Should().Equal(LeeSin);
        comparacion.Metrics.Should().Contain(m => m.Metric == MetricId.DeathsPerMin && m.After < m.Before);
    }

    [Fact]
    public void La_explicacion_habla_de_correlacion_y_nunca_de_causa()
    {
        var historial = new Historial().Tramo(40, "P", Role.Jungle, LeeSin).Tramo(40, "G", Role.Support, Brand);
        var punto = Detectar(historial).Single();

        var texto = BreakPointTextRenderer.Render(punto, id => id switch { Brand => "Brand", LeeSin => "Lee Sin", _ => null });

        texto.Should().StartWith($"Desde el {punto.StartedAt:dd/MM} tu curva pasó de −1 a +1")
            .And.Contain("victorias netas por partida")
            .And.Contain("coincide con")
            .And.Contain("jungla").And.Contain("soporte")
            .And.Contain("empezaste a jugar Brand")
            .And.Contain("dejaste de jugar Lee Sin");
        texto.Should().NotContainAny("porque", "debido a", "causa");
    }

    [Fact]
    public void Formatea_las_pendientes_como_en_la_spec()
    {
        BreakPointTextRenderer.Slope(-0.2).Should().Be("−0,2");
        BreakPointTextRenderer.Slope(0.4).Should().Be("+0,4");
        BreakPointTextRenderer.Slope(0).Should().Be("0");
    }

    [Fact]
    public void Sin_cambios_de_composicion_lo_dice_sin_inventar_motivos()
    {
        var punto = Detectar(new Historial().Tramo(40, "PPG").Tramo(40, "GGP")).Single();

        var texto = BreakPointTextRenderer.Render(punto, _ => null);

        texto.Should().Contain("No coincide con cambios claros de rol, clase ni campeones");
    }

    [Theory]
    [InlineData(0, 25, 3, 30)]
    [InlineData(20, 0, 3, 30)]
    [InlineData(20, 25, 0, 30)]
    [InlineData(20, 25, 3, 10)]
    public void Rechaza_ajustes_invalidos(int ventana, int distancia, int maximo, int comparacion)
    {
        var ajustes = BreakPointSettings.Default with
        {
            Window = ventana, MinDistance = distancia, MaxPoints = maximo, ComparisonSpan = comparacion,
        };

        var accion = () => BreakPointDetector.Detect([], ClaseDe, ajustes);

        accion.Should().Throw<DomainValidationException>();
    }
}
