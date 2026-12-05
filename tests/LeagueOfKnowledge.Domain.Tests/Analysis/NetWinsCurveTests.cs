using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Tests.Builders;
using LeagueOfKnowledge.Domain.Tests.Fixtures;

namespace LeagueOfKnowledge.Domain.Tests.Analysis;

public class NetWinsCurveTests
{
    // 2026-11-02 es lunes.
    private static readonly DateTimeOffset Lunes = MatchBuilder.FechaBase;

    private static AccountMatch Partida(DateTimeOffset inicio, bool gana, bool remake = false)
    {
        var builder = MatchBuilder.Nueva().Empezada(inicio).ConCuenta(Role.Mid, gana);
        return AccountMatch.Of((remake ? builder.Remake() : builder).Build(), MatchBuilder.CuentaHash)!;
    }

    [Fact]
    public void La_serie_acumulada_se_ordena_por_fecha_aunque_lleguen_desordenadas()
    {
        var curva = NetWinsCurve.Build([
            Partida(Lunes.AddHours(2), gana: false),
            Partida(Lunes, gana: true),
            Partida(Lunes.AddHours(1), gana: true),
        ]);

        curva.Points.Select(p => p.Cumulative).Should().Equal(1, 2, 1);
        curva.Points.Select(p => p.StartedAt).Should().BeInAscendingOrder();
    }

    [Fact]
    public void Los_remakes_no_mueven_la_curva()
    {
        var curva = NetWinsCurve.Build([Partida(Lunes, true), Partida(Lunes.AddHours(1), true, remake: true)]);

        curva.Points.Should().ContainSingle();
        curva.Total.Should().Be(1);
    }

    [Fact]
    public void Agrega_por_semana_de_lunes_a_domingo()
    {
        var curva = NetWinsCurve.Build([
            Partida(Lunes, true),
            Partida(Lunes.AddDays(6).AddHours(3), true),
            Partida(Lunes.AddDays(7), false),
            Partida(Lunes.AddDays(15), false),
        ]);

        curva.Weekly.Select(s => s.WeekStart).Should().Equal(
            new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 9), new DateOnly(2026, 11, 16));
        curva.Weekly.Select(s => s.NetWins).Should().Equal(2, -1, -1);
        curva.Weekly.Select(s => s.CumulativeAtEnd).Should().Equal(2, 1, 0);
        curva.Weekly[0].Games.Should().Be(2);
    }

    [Fact]
    public void Sin_partidas_la_curva_esta_vacia()
    {
        var curva = NetWinsCurve.Build([]);

        curva.Points.Should().BeEmpty();
        curva.Weekly.Should().BeEmpty();
        curva.Total.Should().Be(0);
    }

    [Fact]
    public void El_ultimo_punto_es_victorias_menos_derrotas()
    {
        var resultados = new[] { true, true, false, true, false, false, false, true, true, true };
        var partidas = resultados.Select((gana, i) => Partida(Lunes.AddHours(i), gana)).ToList();

        var curva = NetWinsCurve.Build(partidas);

        curva.Total.Should().Be(resultados.Count(g => g) - resultados.Count(g => !g));
        curva.Points[^1].Cumulative.Should().Be(curva.Total);
    }

    [Fact]
    public void Construye_la_curva_de_las_partidas_reales()
    {
        var curva = NetWinsCurve.Build(RiotFixtures.CargarTodas().Select(p => AccountMatch.Of(p, RiotFixtures.CuentaHash)!));

        curva.Points.Should().HaveCount(7);
        curva.Total.Should().Be(3);
        curva.Weekly.Sum(s => s.Games).Should().Be(7);
    }
}
