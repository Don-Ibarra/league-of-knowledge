using LeagueOfKnowledge.Domain.Common;

namespace LeagueOfKnowledge.Domain.Tests.Common;

public class WilsonIntervalTests
{
    private const double Tolerancia = 0.0005;

    [Fact]
    public void Calcula_el_intervalo_al_95_para_50_victorias_en_100_partidas()
    {
        var (inferior, superior) = WilsonInterval.Compute(50, 100);

        inferior.Should().BeApproximately(0.4038, Tolerancia);
        superior.Should().BeApproximately(0.5962, Tolerancia);
    }

    [Fact]
    public void Sin_victorias_el_limite_inferior_es_cero()
    {
        var (inferior, superior) = WilsonInterval.Compute(0, 10);

        inferior.Should().Be(0);
        superior.Should().BeApproximately(0.2775, Tolerancia);
    }

    [Fact]
    public void Con_todas_victorias_el_limite_superior_es_uno()
    {
        var (inferior, superior) = WilsonInterval.Compute(10, 10);

        inferior.Should().BeApproximately(0.7225, Tolerancia);
        superior.Should().Be(1);
    }

    [Fact]
    public void Sin_partidas_el_intervalo_cubre_todo_el_rango()
    {
        WilsonInterval.Compute(0, 0).Should().Be((0d, 1d));
    }

    [Theory]
    [InlineData(11, 10)]
    [InlineData(-1, 10)]
    [InlineData(0, -1)]
    public void Rechaza_conteos_imposibles(int victorias, int partidas)
    {
        var accion = () => WilsonInterval.Compute(victorias, partidas);

        accion.Should().Throw<ArgumentOutOfRangeException>();
    }
}
